using System.Linq;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>Which Cpp2IL file is chosen for which system, the command line it is given, and the addresses built from them.</summary>
internal static class ReleaseTests
{
    private const string Default = DumperRelease.DefaultVersion;

    internal static void Run()
    {
        Check.Section("Cpp2IL release selection");

        var windows = DumperRelease.Resolve("", HostOs.Windows, "x64");
        Check.Equal(Default, windows.Version, "an empty pin means the default release");
        Check.Equal(DumperPackaging.SingleFile, windows.Packaging, "Windows uses the self-contained build of the default release");
        Check.Equal("Cpp2IL-" + Default + "-Windows.exe", windows.AssetName, "Windows asset name");
        Check.Equal("Cpp2IL.exe", windows.ExecutableName, "Windows executable name");
        Check.That(windows.UsesRegistrationPlugin, "the default release takes the stripped-registration plugin");

        Check.Equal("Cpp2IL-" + Default + "-Linux", DumperRelease.Resolve(null, HostOs.Linux, "x64").AssetName, "Linux x64 asset name");
        Check.Equal("Cpp2IL", DumperRelease.Resolve(null, HostOs.Linux, "x64").ExecutableName, "Linux executable has no extension");
        Check.Equal("Cpp2IL-" + Default + "-Linux-ARM64", DumperRelease.Resolve(null, HostOs.Linux, "arm64").AssetName, "Linux ARM64 asset name");
        Check.Equal("Cpp2IL-" + Default + "-OSX", DumperRelease.Resolve(null, HostOs.MacOS, "x64").AssetName, "macOS Intel asset name");
        Check.Equal("Cpp2IL-" + Default + "-OSX-ARM64", DumperRelease.Resolve(null, HostOs.MacOS, "arm64").AssetName, "macOS ARM64 asset name");
        Check.Equal("Cpp2IL-" + Default + "-Windows.exe", DumperRelease.Resolve(null, HostOs.Windows, "arm64").AssetName, "Windows on ARM falls back to the x64 build");

        var beforeArm = DumperRelease.Resolve("2022.1.0-pre-release.20", HostOs.MacOS, "arm64");
        Check.Equal("Cpp2IL-2022.1.0-pre-release.20-OSX", beforeArm.AssetName, "macOS ARM64 uses the Intel build of releases that have no ARM one");
        var noLinuxArm = Check.Fails(() => DumperRelease.Resolve("2022.1.0-pre-release.20", HostOs.Linux, "arm64"), "Linux ARM64 with a release that has no ARM build is refused");
        Check.Contains(noLinuxArm.Advice, "il2cpp.dumper_version", "...and the advice names the setting to change");

        var framework = DumperRelease.Resolve(" 2022.1.0-pre-release.15 ", HostOs.Windows, "x64");
        Check.Equal("2022.1.0-pre-release.15", framework.Version, "a pinned version is trimmed");
        Check.Equal(DumperPackaging.FrameworkArchive, framework.Packaging, "older releases on Windows use the .NET Framework archive");
        Check.Equal("Cpp2IL-2022.1.0-pre-release.15-Windows-Netframework472.zip", framework.AssetName, "framework archive asset name");
        Check.That(!framework.UsesRegistrationPlugin, "the framework build takes no plugin");
        Check.That(framework.HasProcessors, "2022.1 pre-releases use processors");

        var boundary = DumperRelease.Resolve("2022.1.0-pre-release.18", HostOs.Windows, "x64");
        Check.Equal(DumperPackaging.SingleFile, boundary.Packaging, "pre-release.18 is the first self-contained release on Windows");
        Check.That(boundary.UsesRegistrationPlugin, "...and the first to take the plugin");
        Check.Equal(DumperPackaging.FrameworkArchive, DumperRelease.Resolve("2022.1.0-pre-release.17", HostOs.Windows, "x64").Packaging, "pre-release.17 is still a framework archive on Windows");

        var olderLinux = DumperRelease.Resolve("2022.1.0-pre-release.15", HostOs.Linux, "x64");
        Check.Equal(DumperPackaging.SingleFile, olderLinux.Packaging, "Linux always uses the single-file build");
        Check.That(!olderLinux.UsesRegistrationPlugin, "...without the plugin before pre-release.18");

        var legacy = DumperRelease.Resolve("2022.0.7", HostOs.Windows, "x64");
        Check.Equal(DumperPackaging.FrameworkArchive, legacy.Packaging, "2022.0 releases on Windows use the framework archive");
        Check.That(!legacy.HasProcessors, "2022.0 releases have no processors");

        foreach (var nonsense in new[] { "latest", "../../evil", "2022.1.0 pre", "v1/2" })
        {
            var refused = Check.Fails(() => DumperRelease.Resolve(nonsense, HostOs.Windows, "x64"), "'" + nonsense + "' is refused as a release name");
            Check.Contains(refused.Message, "il2cpp.dumper_version", "...and the message names the setting");
        }

        Check.Section("Cpp2IL command line");

        var game = new GameInputs { GameDirectory = "/games/My Game", ExecutableName = "Game" };
        Check.Equal(
            "--game-path|/games/My Game|--exe-name|Game|--output-as|dummydll|--use-processor|attributeanalyzer|attributeinjector",
            string.Join("|", windows.Arguments(game, new GeneratorSettings())),
            "default arguments");
        Check.Equal(
            "--verbose|--game-path|/games/My Game|--exe-name|Game|--output-as|dummydll|--use-processor|attributeanalyzer|attributeinjector|callanalyzer|nativemethoddetector",
            string.Join("|", windows.Arguments(game, new GeneratorSettings { Verbose = true, CallAnalyser = true, NativeMethodDetector = true })),
            "verbose output and both optional processors");
        Check.Equal(
            "--game-path|/games/My Game|--exe-name|Game|--skip-analysis|--skip-metadata-txts|--disable-registration-prompts",
            string.Join("|", legacy.Arguments(game, new GeneratorSettings { CallAnalyser = true })),
            "2022.0 releases get the older switches and no processors");
        Check.That(!legacy.Processors(new GeneratorSettings { CallAnalyser = true }).Any(), "a release without processors reports none");

        Check.Section("Download addresses");

        var sources = new GeneratorConfig().ToSources("/kiln/Generator.cfg");
        Check.Equal(
            "https://github.com/SamboyCoding/Cpp2IL/releases/download/" + Default + "/Cpp2IL-" + Default + "-Windows.exe",
            sources.DumperAsset(windows.Version, windows.AssetName),
            "default Cpp2IL address");
        Check.Equal(
            "https://github.com/SamboyCoding/Cpp2IL/releases/download/" + Default + "/Cpp2IL.Plugin.StrippedCodeRegSupport.dll",
            sources.DumperAsset(windows.Version, DumperRelease.RegistrationPlugin),
            "default plugin address");
        Check.Equal("https://unity.bepinex.dev/libraries/2021.3.16.zip", sources.UnityLibraries("2021.3.16"), "default Unity library address");

        var mirror = new RemoteSources("https://mirror.example/cpp2il/{version}/{asset}", "http://mirror.example/unity/{version}/libs.zip", "/kiln/Generator.cfg");
        Check.Equal("https://mirror.example/cpp2il/1.0.0%2Bbuild/Cpp2IL-1.0.0%2Bbuild-Linux", mirror.DumperAsset("1.0.0+build", "Cpp2IL-1.0.0+build-Linux"), "a mirror address is filled in, with awkward characters escaped");
        Check.Equal("http://mirror.example/unity/6000.0.23/libs.zip", mirror.UnityLibraries("6000.0.23"), "a plain http mirror is accepted");

        foreach (var broken in new[] { "mirror.example/{version}.zip", "ftp://mirror.example/{version}.zip", "file:///tmp/{version}.zip" })
        {
            var refused = Check.Fails(() => new RemoteSources(Endpoints.Cpp2IlRelease, broken, "/kiln/Generator.cfg").UnityLibraries("2021.3.16"), "'" + broken + "' is refused as an address");
            Check.Contains(refused.Advice, "/kiln/Generator.cfg", "...and the advice names the settings file");
        }
    }
}
