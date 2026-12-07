using System.IO;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>Offline mode: nothing is fetched, cached files are used, and what is missing is named precisely.</summary>
internal static class OfflineTests
{
    internal static void Run()
    {
        Check.Section("Offline mode: the file supply");

        var fixture = new Fixture("offline");
        var offline = new GeneratorSettings { Offline = true };
        var fetchersCreated = 0;
        var supply = new FileSupply(true, () => { fetchersCreated++; return fixture.Fetcher; }, new Logger("Il2CppGenerator"), fixture.Layout.ConfigFile);

        var wanted = new RemoteFile("Widget 1.0", "https://example.invalid/widget.bin", Path.Combine(fixture.Root, "cache", "widget.bin"));
        var missing = Check.Fails(() => supply.Ensure(wanted), "a file that is not cached is a failure when offline");
        Check.Contains(missing.Message, "Widget 1.0", "...the message says what is missing");
        Check.Contains(missing.Message, "il2cpp.offline", "...and why it was not downloaded");
        Check.Contains(missing.Advice, wanted.Destination, "...the advice gives the exact path to put the file at");
        Check.Contains(missing.Advice, wanted.Address, "...and where to get it");
        Check.Equal(0, fetchersCreated, "no fetcher is even created when offline");
        Check.That(!File.Exists(wanted.Destination), "nothing is written in place of the missing file");

        Directory.CreateDirectory(Path.GetDirectoryName(wanted.Destination));
        File.WriteAllText(wanted.Destination, "supplied by hand");
        supply.Ensure(wanted);
        Check.Equal("supplied by hand", File.ReadAllText(wanted.Destination), "a file supplied by hand is accepted as it is");
        Check.Equal(0, fetchersCreated, "...still without creating a fetcher");

        Check.Section("Online mode: the file supply");

        var online = new FileSupply(false, () => { fetchersCreated++; return fixture.Fetcher; }, new Logger("Il2CppGenerator"), fixture.Layout.ConfigFile);
        online.Ensure(wanted);
        Check.Equal(0, fixture.Fetcher.Requests.Count, "a cached file is not downloaded again");

        var second = new RemoteFile("Gadget 2.0", "https://example.invalid/gadget.bin", Path.Combine(fixture.Root, "cache", "gadget.bin"));
        online.Ensure(second);
        Check.Equal("https://example.invalid/gadget.bin", string.Join("|", fixture.Fetcher.Requests), "a missing file is fetched from its address");
        Check.That(File.Exists(second.Destination), "...and lands at its destination");

        fixture.Fetcher.FailWith = "the server has no such file (HTTP 404).";
        var third = new RemoteFile("Gizmo 3.0", "https://example.invalid/gizmo.bin", Path.Combine(fixture.Root, "cache", "gizmo.bin"));
        var failed = Check.Fails(() => online.Ensure(third), "a failed download is reported");
        Check.Equal("Could not download Gizmo 3.0: the server has no such file (HTTP 404).", failed.Message, "...with the reason in the message");
        Check.Contains(failed.Advice, third.Destination, "...the advice says where a hand-downloaded copy goes");
        Check.Contains(failed.Advice, fixture.Layout.ConfigFile, "...and where the address can be changed");
        fixture.Fetcher.FailWith = null;

        Check.Section("Offline mode: Cpp2IL");

        var requestsBefore = fixture.Fetcher.Requests.Count;

        // Windows, default release: one executable and one plugin.
        var context = fixture.Context(offline, HostOs.Windows);
        var home = fixture.Layout.DumperDirectory(DumperRelease.DefaultVersion);
        var noTool = Check.Fails(() => new Cpp2IlStep().Run(context), "without a cached Cpp2IL the step fails");
        Check.Contains(noTool.Advice, Path.Combine(home, "Cpp2IL.exe"), "...naming the path the executable belongs at");
        Check.Contains(noTool.Advice, "Cpp2IL-" + DumperRelease.DefaultVersion + "-Windows.exe", "...and the release file to download");

        Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "Cpp2IL.exe"), "placeholder");
        var noPlugin = Check.Fails(() => new Cpp2IlStep().Run(context), "with the executable but not the plugin the step still fails");
        Check.Contains(noPlugin.Advice, Path.Combine(home, "Plugins", "Cpp2IL.Plugin.StrippedCodeRegSupport.dll"), "...naming the path the plugin belongs at");

        // Windows, old release: a zip archive.
        var oldContext = fixture.Context(new GeneratorSettings { Offline = true, DumperVersion = "2022.1.0-pre-release.15" }, HostOs.Windows);
        var noArchive = Check.Fails(() => new Cpp2IlStep().Run(oldContext), "an archived release that is not cached fails");
        Check.Contains(noArchive.Advice, Path.Combine(fixture.Layout.Home, "Cpp2IL", "2022.1.0-pre-release.15.zip"), "...naming the path the archive belongs at");
        Check.Contains(noArchive.Advice, "Cpp2IL-2022.1.0-pre-release.15-Windows-Netframework472.zip", "...and the release file to download");

        Check.Section("Offline mode: Unity libraries");

        var unity = fixture.Context(offline);
        var archive = fixture.Layout.UnityLibrariesArchive(Fixture.Engine);
        var noLibraries = Check.Fails(() => new UnityLibrariesStep().Run(unity), "without cached Unity libraries the step fails");
        Check.Contains(noLibraries.Message, "Unity " + Fixture.Engine, "...the message names the engine version");
        Check.Contains(noLibraries.Advice, archive, "...the advice names the path the archive belongs at");
        Check.Contains(noLibraries.Advice, "https://unity.bepinex.dev/libraries/" + Fixture.Engine + ".zip", "...and where it can be downloaded");

        Fixture.WriteZip(archive, ("UnityEngine.dll", "a"), ("UnityEngine.CoreModule.dll", "b"), ("readme.txt", "c"));
        new UnityLibrariesStep().Run(unity);
        var folder = fixture.Layout.UnityLibrariesDirectory(Fixture.Engine);
        Check.Equal(folder, unity.UnityLibrariesDirectory, "an archive supplied by hand is unpacked and used");
        Check.Equal(2, Directory.GetFiles(folder).Length, "...only the libraries are taken from it");
        Check.That(!File.Exists(archive), "...and the archive is removed once unpacked");

        var again = fixture.Context(offline);
        new UnityLibrariesStep().Run(again);
        Check.Equal(folder, again.UnityLibrariesDirectory, "the unpacked libraries are reused on the next run");
        Check.Equal(requestsBefore, fixture.Fetcher.Requests.Count, "none of the offline steps reached the fetcher");

        var unknownEngine = fixture.Context(offline, game: new GameInputs { GameDirectory = fixture.Game.GameDirectory, ExecutableName = "Game", GameAssembly = fixture.Game.GameAssembly, Metadata = fixture.Game.Metadata, EngineVersion = null });
        var noVersion = Check.Fails(() => new UnityLibrariesStep().Run(unknownEngine), "an undetected engine version stops the step");
        Check.Contains(noVersion.Advice, "unity.version_override", "...and the advice names the setting that fixes it");

        Check.Section("Online mode: Unity libraries");

        var onlineFixture = new Fixture("online");
        onlineFixture.Fetcher.Respond = (_, destination) => Fixture.WriteZip(destination, ("Managed/UnityEngine.dll", "a"), ("Managed/UnityEngine.UI.dll", "b"));
        var fetched = onlineFixture.Context();
        new UnityLibrariesStep().Run(fetched);
        Check.Equal("https://unity.bepinex.dev/libraries/" + Fixture.Engine + ".zip", string.Join("|", onlineFixture.Fetcher.Requests), "missing libraries are fetched from the configured address");
        Check.Equal(2, Directory.GetFiles(fetched.UnityLibrariesDirectory, "*.dll").Length, "...and unpacked flat even when the archive nests them in a folder");

        var emptyFixture = new Fixture("empty-archive");
        emptyFixture.Fetcher.Respond = (_, destination) => Fixture.WriteZip(destination, ("readme.txt", "nothing useful"));
        var useless = Check.Fails(() => new UnityLibrariesStep().Run(emptyFixture.Context()), "an archive with no libraries in it is rejected");
        Check.Contains(useless.Message, "contains no .dll files", "...and the message says why");
        Check.That(!Directory.Exists(emptyFixture.Layout.UnityLibrariesDirectory(Fixture.Engine)), "...leaving no empty folder to be mistaken for a cache");
    }
}
