using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kiln.Events;
using Kiln.Logging;
using Kiln.Modding;
using Kiln.Modding.Formats;
using Kiln.Settings;

namespace Kiln.Tests;

internal static class AddonTests
{
    private static readonly List<LogEntry> Lines = new();

    internal static void Run()
    {
        Log.Written += Lines.Add;
        try
        {
            Requirements();
            RealAddonFile();
            CustomFormat();
        }
        finally
        {
            Log.Written -= Lines.Add;
        }
    }

    private static void Requirements()
    {
        Check.Section("Addon requirements");

        Check.That(RequirementCheck.Failure(new AddonRequirements()) == null, "an addon with no requirements runs anywhere");

        var wrongBackend = new AddonRequirements { Backend = ScriptingBackend.Mono };
        Check.That(RequirementCheck.Failure(wrongBackend)?.Contains("Mono") == true, "wrong scripting backend is refused, and says which it wanted");

        var rightBackend = new AddonRequirements { Backend = Platform.Backend };
        Check.That(RequirementCheck.Failure(rightBackend) == null, "matching backend passes");

        var tooNew = new AddonRequirements { MinimumLoader = new Semver.SemVersion(99, 0, 0) };
        Check.That(RequirementCheck.Failure(tooNew)?.Contains("99.0.0") == true, "a newer minimum loader version is refused");

        var otherGame = new AddonRequirements();
        otherGame.Games.Add(new GameTarget("Nobody", "Nothing"));
        Check.That(RequirementCheck.Failure(otherGame)?.Contains("Nobody / Nothing") == true, "an addon for another game is refused");
        otherGame.Games.Add(new GameTarget(null, null));
        Check.That(RequirementCheck.Failure(otherGame) == null, "unless it also declares itself universal");

        var otherOs = new AddonRequirements();
        otherOs.OperatingSystems.Add(Platform.IsWindows ? HostOs.Linux : HostOs.Windows);
        Check.That(RequirementCheck.Failure(otherOs) != null, "an addon for another operating system is refused");

        var needsMissing = new AddonRequirements();
        needsMissing.Dependencies.Add("DefinitelyNotInstalled");
        needsMissing.Dependencies.Add("Kiln");
        Check.Equal("DefinitelyNotInstalled", string.Join(",", RequirementCheck.MissingDependencies(needsMissing)), "only dependencies that cannot be found are reported missing");
    }

    private static void RealAddonFile()
    {
        Check.Section("Loading a real addon file");

#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var built = Path.Combine(Program.RepoRoot, "artifacts", "examples", configuration, "ExampleMod", "net6.0", "ExampleMod.dll");
        Check.That(File.Exists(built), "the example mod has been built: " + built);
        if (!File.Exists(built))
            return;

        // Load it from the Mods folder, the way a user would have installed it.
        var installed = Path.Combine(Paths.ModsDirectory, "ExampleMod.dll");
        File.Copy(built, installed, true);

        Lines.Clear();
        var source = AddonLoader.LoadFile(installed);
        Check.That(source != null, "the file loads");
        if (source == null)
            return;

        var addon = AddonRegistry.Find("Example Mod");
        Check.That(addon is KilnMod && addon.IsLoaded, "its mod is registered and loaded");
        Check.Equal("1.0.0", addon?.Info.Version, "version comes from the [Addon] attribute");
        Check.Equal("Kiln contributors", addon?.Info.Author, "author comes from the [Addon] attribute");
        Check.Equal("https://example.invalid/example-mod", addon?.Info.Link, "named attribute arguments are read");
        Check.That(addon != null && addon.Colour == new Argb(0xFF46C46E), "[AddonColour] sets the log colour");
        Check.Equal(64, source.Hash.Length, "the file's SHA-256 is recorded");
        Check.That(ReferenceEquals(source, AddonRegistry.FindAssembly("ExampleMod")), "the assembly can be found by name");
        Check.That(Lines.Any(line => line.Tag == "Example Mod" && line.Text.StartsWith("Loaded into")), "OnLoad ran, and its log line carries the mod's name");
        Check.Equal(3, KilnSettings.Find("ExampleMod")?.Value<int>("Ticks") ?? -1, "the mod's settings group exists with its defaults");

        var frames = addon.GetType().GetProperty("FramesSeen");
        for (var i = 0; i < 5; i++)
            KilnEvents.Update.Raise();
        Check.Equal(5, (int)frames.GetValue(addon), "overridden per-frame methods receive the event");

        Lines.Clear();
        KilnEvents.SceneLoaded.Raise(2, "Menu");
        Check.That(Lines.Any(line => line.Text == "Hello, Menu (scene 2)."), "scene events reach mods");

        Lines.Clear();
        AddonLoader.OpenPatching();
        AddonLoader.MarkStarted();
        KilnSettings.Find("ExampleMod").Get<int>("Ticks").Value = 1000;
        Check.That(Lines.Any(line => line.Text == "Ticks changed from 3 to 60."), "setting validators and change events work from inside a mod");

        Lines.Clear();
        Check.That(AddonLoader.LoadFile(installed) == null, "loading the same file twice is refused");
        Check.That(Lines.Any(line => line.Severity == Hosting.LogSeverity.Warning && line.Text.Contains("already loaded")), "with a warning that says why");

        addon.Unload("test finished");
        Check.That(!addon.IsLoaded && AddonRegistry.Find("Example Mod") == null, "Unload removes the mod from the registry");
        KilnEvents.Update.Raise();
        Check.Equal(5, (int)frames.GetValue(addon), "and it stops receiving events");
    }

    // ---- a compatibility-layer style format, the way an extension would add one --------------

    private sealed class RecordingMod : KilnMod
    {
        internal static readonly List<string> Journal = new();
        private readonly string _name;
        private readonly bool _failOnLoad;

        internal RecordingMod(string name, bool failOnLoad = false)
        {
            _name = name;
            _failOnLoad = failOnLoad;
        }

        public override void OnLoad()
        {
            if (_failOnLoad)
                throw new InvalidOperationException("deliberate test failure");
            Journal.Add(_name + ":load");
        }

        public override void OnReady() => Journal.Add(_name + ":ready");
        public override void OnUnload() => Journal.Add(_name + ":unload");
    }

    private sealed class TableFormat : IAddonFormat
    {
        internal readonly Dictionary<string, Func<AddonCandidate>> Table = new();

        public string Name => "Test";

        public IEnumerable<AddonCandidate> Describe(Assembly assembly)
        {
            if (Table.TryGetValue(assembly.GetName().Name, out var describe))
                yield return describe();
        }
    }

    private static void CustomFormat()
    {
        Check.Section("Custom addon formats");

        var format = new TableFormat();
        AddonFormats.Register(format);

        AddonCandidate Candidate(string name, bool fail = false) => new AddonCandidate
        {
            Kind = AddonKind.Mod,
            Info = new AddonInfo(name, "2.0.0", "tests"),
            Type = typeof(RecordingMod),
            Create = () => new RecordingMod(name, fail),
        };

        format.Table["FormatGood"] = () => Candidate("Good");
        format.Table["FormatWrongBackend"] = () =>
        {
            var candidate = Candidate("WrongBackend");
            candidate.Requirements.Backend = ScriptingBackend.Mono;
            return candidate;
        };
        format.Table["FormatFailing"] = () => Candidate("Failing", fail: true);
        format.Table["FormatNeedy"] = () =>
        {
            var candidate = Candidate("Needy");
            candidate.Requirements.Dependencies.Add("DefinitelyNotInstalled");
            return candidate;
        };

        var folder = Path.Combine(Program.Sandbox, "format-mods");
        Directory.CreateDirectory(folder);
        string File(string name) => ResolverTests.WriteEmptyAssembly(folder, name, new Version(1, 0, 0, 0));

        Lines.Clear();
        Check.That(AddonLoader.LoadFile(File("FormatGood")) != null, "a file recognised by a registered format loads");
        Check.Equal("Good:load,Good:ready", string.Join(",", RecordingMod.Journal), "its addon is created, loaded and - since start-up is over - readied straight away");
        Check.That(AddonRegistry.Find("Good")?.Log.Tag == "Good", "and gets a logger in its own name");

        RecordingMod.Journal.Clear();
        AddonLoader.LoadFile(File("FormatWrongBackend"));
        Check.That(RecordingMod.Journal.Count == 0 && AddonRegistry.Find("WrongBackend") == null, "a candidate whose requirements fail is never created");
        Check.That(Lines.Any(line => line.Severity == Hosting.LogSeverity.Warning && line.Text.StartsWith("Skipping WrongBackend")), "and the log says why it was skipped");

        AddonLoader.LoadFile(File("FormatNeedy"));
        Check.That(AddonRegistry.Find("Needy") == null && Lines.Any(line => line.Text.Contains("DefinitelyNotInstalled")), "a missing dependency skips the addon and names the dependency");

        AddonLoader.LoadFile(File("FormatFailing"));
        Check.That(AddonRegistry.Find("Failing") == null, "an addon that throws while loading is not left registered");
        Check.That(Lines.Any(line => line.Severity == Hosting.LogSeverity.Error && line.Tag == "Failing"), "and the failure is logged under its name");

        Check.That(AddonLoader.LoadFile(File("FormatUnknown")) == null && AddonRegistry.FindAssembly("FormatUnknown") == null, "a file no format recognises is treated as a plain library");

        RecordingMod.Journal.Clear();
        AddonRegistry.Find("Good").Unload();
        Check.Equal("Good:unload", string.Join(",", RecordingMod.Journal), "OnUnload runs when an addon is removed");
    }
}
