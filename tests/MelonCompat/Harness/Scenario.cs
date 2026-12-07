using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kiln;
using Kiln.Engine;
using Kiln.Events;
using Kiln.Game;
using Kiln.Hosting;
using Kiln.Logging;
using Kiln.Modding;
using Kiln.Modding.Formats;
using Kiln.Resolving;
using Kiln.Settings;

namespace MelonCompat.Harness;

/// <summary>The test itself: start Kiln up, load the sample melons, and check what they experienced.</summary>
internal static class Scenario
{
    private static readonly List<LogEntry> Lines = new();

    private static int _frames;

    private static string _sandbox => Program.Sandbox;
    private static string _samples => Program.Samples;
    private static Tee _console => Program.Console;

    private static void Report(string line) => Program.Report(line);

    internal static void Run()
    {
        Log.Written += Lines.Add;

        var engine = StartKiln();
        LayerIsAttached();
        PluginLifecycle(engine);
        ModForAnotherGame();
        FinishStartup(engine);

        var mod = ModLoadedWhileRunning();
        if (mod != null)
        {
            Logging();
            FramesScenesAndCoroutines(engine, mod);
            Preferences(mod);
            WiderApi(engine);
            Shutdown(mod);
        }
    }

    // ---- the parts the harness plays ---------------------------------------------------------------

    private static EngineDouble StartKiln()
    {
        Check.Section("Start-up (the harness stands in for the native bootstrap)");

        // What the bootstrap hands over: the game folder, and no configuration overrides.
        var configType = Internals.KilnType("Kiln.KilnConfig");
        var config = Internals.Call(configType, "FromHandoff", _sandbox + "\n");
        Internals.Set(configType, "Active", config);
        Internals.Call(typeof(Paths), "Initialise", config);

        // What Kiln reads from the game's files, which do not exist here.
        Internals.Set(typeof(GameInfo), "Developer", "Example Studio");
        Internals.Set(typeof(GameInfo), "Name", "Example Game");
        Internals.Set(typeof(GameInfo), "Version", "1.0.0");

        // A preferences file left behind by an earlier session under MelonLoader.
        File.WriteAllText(Path.Combine(Paths.UserDataDirectory, "MelonPreferences.cfg"),
            "[SampleMod]\n" +
            "# How many things to spawn.\n" +
            "SpawnCount = 9\n" +
            "Greeting = \"from an earlier session\"\n" +
            "\n" +
            "[SomeOtherMod]\n" +
            "Untouched = true\n");

        // The same steps, in the same order, as Kiln.Loader.Initialise.
        Internals.Call(typeof(AssemblyProbe), "Install");
        AssemblyProbe.AddDirectory(Paths.RuntimeDirectory);
        AssemblyProbe.AddDirectory(Path.Combine(Paths.RuntimeDirectory, "Extensions"));
        Internals.Call(typeof(KilnSettings), "Initialise");
        Internals.Call(Internals.KilnType("Kiln.Loader"), "LoadExtensions");

        Check.Equal(Path.Combine(_sandbox, "UserData"), Paths.UserDataDirectory, "Kiln is working inside the throwaway game folder");
        return new EngineDouble();
    }

    private static Assembly Layer()
        => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "MelonLoader");

    private static void LayerIsAttached()
    {
        Check.Section("The compatibility layer is found and attached by Kiln itself");

        var layer = Layer();
        Check.That(layer != null, "an assembly named MelonLoader was loaded from the Extensions folder");
        if (layer == null)
            throw new InvalidOperationException("The compatibility layer did not load; nothing else can be tested.");

        Check.Equal(Paths.Join(Paths.RuntimeDirectory, "Extensions", "MelonLoader.dll"), layer.Location, "it is the file in the Extensions folder of the installed Kiln");
        Check.Equal("0.7.4.0", layer.GetName().Version.ToString(), "its assembly version is the MelonLoader API level it reproduces");
        Check.That(layer.GetCustomAttributes(typeof(Kiln.Components.KilnComponentAttribute), false).Length == 1, "it declares itself with [assembly: KilnComponent]");

        var formats = (IAddonFormat[])Internals.Call(typeof(AddonFormats), "Snapshot");
        Check.That(formats.Any(format => format.Name == "MelonLoader"), "its Attach() registered an addon format called MelonLoader");
        Check.That(Lines.All(line => line.Severity != LogSeverity.Error), "nothing was logged as an error while attaching");
    }

    private static void PluginLifecycle(EngineDouble engine)
    {
        Check.Section("A MelonLoader plugin, from the Plugins folder");

        Install("SamplePlugin", Paths.PluginsDirectory);
        Internals.Call(typeof(AddonLoader), "LoadStage", AddonKind.Plugin);
        Internals.Call(typeof(AddonLoader), "PatchPlugins");

        var plugin = AddonRegistry.Find("Sample Plugin");
        Check.That(plugin is KilnPlugin && plugin.IsLoaded, "Kiln registered it as a plugin");
        Check.Equal("0.9.0", plugin?.Info.Version, "version comes from [MelonInfo]");
        Check.Equal("Plugin Author", plugin?.Info.Author, "author comes from [MelonInfo]");
        Check.That(ReferenceEquals(plugin, AddonRegistry.Find("example.sample-plugin")), "[MelonID] became the addon's id");

        Raise(KilnEvents.PreInitialise);
        Raise(KilnEvents.GameStarting);
        Raise(KilnEvents.ModsLoading);
        Check.Equal("pre-initialization, early-start, pre-mods-loaded", string.Join(", ", Journal("SamplePlugin", "SamplePlugin.Plugin").ToArray()), "the pre-game callbacks ran in MelonLoader's order");
    }

    private static void ModForAnotherGame()
    {
        Check.Section("A mod declared for a different game");

        Lines.Clear();
        Install("OtherGameMod", Paths.ModsDirectory);
        Internals.Call(typeof(AddonLoader), "LoadStage", AddonKind.Mod);

        Check.That(AddonRegistry.Find("Other Game Mod") == null, "it is not registered");
        Check.That(Lines.Any(line => line.Severity == LogSeverity.Warning && line.Text.Contains("Another Studio / Another Game")), "Kiln says which game it was made for");

        var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "OtherGameMod");
        var ran = loaded?.GetType("OtherGameMod.Mod")?.GetField("Ran")?.GetValue(null);
        Check.Equal((object)false, ran, "none of its callbacks ran");
        File.Delete(Path.Combine(Paths.ModsDirectory, "OtherGameMod.dll"));
    }

    private static void FinishStartup(EngineDouble engine)
    {
        Check.Section("The rest of start-up (the harness stands in for the engine)");

        // As Kiln.Loader.Start does once the game is up, with the double in place of an engine module.
        Raise(KilnEvents.EngineConnecting);
        Internals.Set(Internals.KilnType("Kiln.Engine.EngineLink"), "Bridge", engine);
        Internals.Call(typeof(Coroutines), "Flush");
        Internals.Call(typeof(AddonLoader), "OpenPatching");
        Raise(KilnEvents.Started);
        Internals.Call(typeof(AddonLoader), "MarkStarted");

        Check.Equal("pre-initialization, early-start, pre-mods-loaded, pre-support-module, application-started, init",
            string.Join(", ", Journal("SamplePlugin", "SamplePlugin.Plugin").ToArray()), "the plugin saw the whole start-up sequence");
    }

    // ---- the mod -----------------------------------------------------------------------------------

    private static KilnAddon ModLoadedWhileRunning()
    {
        Check.Section("A MelonLoader mod, loaded with AddonLoader.LoadFile");

        Lines.Clear();
        _console.Clear();
        var source = AddonLoader.LoadFile(Install("SampleMod", Paths.ModsDirectory));
        Check.That(source != null, "the file loads");
        if (source == null)
        {
            foreach (var line in Lines)
                Report("      " + line.Severity + ": " + line.Text);
            return null;
        }

        var mod = AddonRegistry.Find("Sample Mod");
        Check.That(mod is KilnMod && mod.IsLoaded, "Kiln registered it as a mod");
        Check.Equal("1.2.3", mod?.Info.Version, "version comes from [MelonInfo]");
        Check.Equal("Mod Author", mod?.Info.Author, "author comes from [MelonInfo]");
        Check.Equal("https://example.invalid/sample-mod", mod?.Info.Link, "download link comes from [MelonInfo]");
        Check.Equal(5, mod?.Priority ?? -1, "[MelonPriority] became the addon's priority");
        Check.That(mod != null && mod.Colour == new Argb(0xFFFF8C00), "[MelonColor] became the addon's log colour");

        var journal = Journal("SampleMod", "SampleMod.Mod");
        Check.That(journal.Contains("init"), "OnInitializeMelon ran");
        Check.Equal("early, init", string.Join(", ", journal.Take(2).ToArray()), "after OnEarlyInitializeMelon");
        Check.That(journal.Contains("answer:42"), "its [HarmonyPatch] class was applied automatically before OnInitializeMelon");
        Check.That(journal.Contains("twice:12"), "a patch made through the mod's HarmonyInstance works");
        Check.That(journal.Contains("volume:1"), "a ValueRange validator clamps an out-of-range value");
        Check.That(journal.Contains("userdata-exists:True"), "MelonEnvironment.UserDataDirectory points at a real folder");

        var melons = Internals.Get(Layer().GetType("MelonLoader.MelonBase", true), "RegisteredMelons") as System.Collections.ICollection;
        Check.Equal(2, melons?.Count ?? -1, "MelonBase.RegisteredMelons lists the plugin and the mod");
        return mod;
    }

    private static void Logging()
    {
        Check.Section("Log lines carry the mod's name");

        Check.That(Lines.Any(line => line.Tag == "Sample Mod" && line.Text == "Sample Mod v1.2.3 by Mod Author is starting on MelonLoader 0.7.4."),
            "LoggerInstance.Msg is tagged, and BuildInfo.Version reports 0.7.4");
        Check.That(Lines.Any(line => line.Tag == "Sample Mod" && line.Text == "A line through the static logger."),
            "the static MelonLogger.Msg finds its calling mod");
        Check.That(Lines.Any(line => line.Tag == "Sample Mod" && line.Severity == LogSeverity.Warning && line.Text == "A warning."),
            "warnings keep their severity");
        Check.That(Lines.Any(line => line.Tag == "Sample Mod" && line.Text == "A line in a console colour." && line.TextColour != Lines[0].TextColour),
            "a ConsoleColor overload colours the text");
        Check.That(_console.Text.Contains("[Sample Mod] A line through the static logger."),
            "on the console the line reads \"[Sample Mod] ...\"");
        Check.That(Lines.Any(line => line.Text.StartsWith("User data lives in " + Paths.UserDataDirectory + ". Il2Cpp game: " + Platform.IsIl2Cpp + ". settings: 7.")),
            "MelonEnvironment and MelonUtils answer from Kiln");
        Check.That(Lines.All(line => line.Severity != LogSeverity.Error), "nothing was logged as an error");
    }

    private static void FramesScenesAndCoroutines(EngineDouble engine, KilnAddon mod)
    {
        Check.Section("Frames, scenes and coroutines");

        var journal = Journal("SampleMod", "SampleMod.Mod");
        Check.That(journal.Contains("coroutine:1") && !journal.Contains("coroutine:2"), "MelonCoroutines.Start handed the coroutine to the engine, which ran it to its first yield");

        Raise(KilnEvents.FirstFrame);
        Check.That(journal.Contains("late-init"), "OnLateInitializeMelon ran on the first frame");
        Check.That(Journal("SamplePlugin", "SamplePlugin.Plugin").Contains("late-init"), "for the plugin as well");

        for (var frame = 0; frame < 3; frame++)
            Frame(engine);
        Check.That(journal.Contains("coroutine:3"), "the coroutine ran to its end over the following frames");

        Raise(KilnEvents.SceneLoaded, 2, "Menu");
        Raise(KilnEvents.SceneReady, 2, "Menu");
        Raise(KilnEvents.SceneUnloaded, 1, "Intro");
        Check.That(journal.Contains("scene-loaded:2:Menu"), "OnSceneWasLoaded");
        Check.That(journal.Contains("scene-initialized:2:Menu"), "OnSceneWasInitialized");
        Check.That(journal.Contains("scene-unloaded:1:Intro"), "OnSceneWasUnloaded");
        Check.That(Lines.Any(line => line.Tag == "Sample Mod" && line.Text == "Scene Menu (2) was loaded."), "and the mod can log from a scene callback");
    }

    private static void Preferences(KilnAddon mod)
    {
        Check.Section("Preferences live in UserData/MelonPreferences.cfg");

        var journal = Journal("SampleMod", "SampleMod.Mod");
        var path = Path.Combine(Paths.UserDataDirectory, "MelonPreferences.cfg");

        Check.That(Lines.Any(line => line.Text == "Settings: SpawnCount=9, Greeting=from an earlier session, Volume=0.5, Difficulty=Normal."),
            "values saved by an earlier session are read back; the rest take their defaults");

        // One store, two APIs: the category the mod created is an ordinary Kiln settings group.
        var group = KilnSettings.Find("SampleMod");
        Check.That(group != null, "the category is visible to Kiln as a settings group");
        Check.Equal(path, group?.FilePath, "stored in MelonPreferences.cfg, not in Kiln's own settings file");
        if (group == null)
            return;

        group.Get<int>("SpawnCount").Value = 12;
        Check.That(journal.Contains("spawn-count:9->12"), "a change made through Kiln raises the entry's OnEntryValueChanged");

        var preferences = Layer().GetType("MelonLoader.MelonPreferences", true);
        var viaMelonApi = preferences.GetMethod("GetEntryValue").MakeGenericMethod(typeof(int)).Invoke(null, new object[] { "SampleMod", "SpawnCount" });
        Check.Equal((object)12, viaMelonApi, "and MelonPreferences.GetEntryValue sees the new value");

        Internals.Call(preferences, "Save");
        Check.That(journal.Contains("preferences-saved") && journal.Contains("preferences-saved:MelonPreferences.cfg"), "MelonPreferences.Save() calls both OnPreferencesSaved overloads");

        var written = File.ReadAllText(path).Replace("\r\n", "\n");
        Report("      ---- MelonPreferences.cfg as written ----");
        foreach (var line in written.TrimEnd('\n').Split('\n'))
            Report("      " + line);
        Report("      -----------------------------------------");

        var expected = string.Join("\n", new[]
        {
            "[SampleMod]",
            "# How many things to spawn.",
            "SpawnCount = 12",
            "Greeting = \"from an earlier session\"",
            "# Between 0 and 1.",
            "Volume = 1.0",
            "Enabled = true",
            "Difficulty = \"Normal\"",
            "Favourites = [ \"apple\", \"melon\", ]",
            "\"Key With Spaces\" = 7",
            "",
            "[SomeOtherMod]",
            "Untouched = true",
        });
        Check.Equal(expected, written.Trim('\n'), "the file has MelonLoader's shape: one table per category, descriptions as comments, other mods' sections untouched");
    }

    private static void WiderApi(EngineDouble engine)
    {
        Check.Section("The less travelled parts of the API (ToolkitMod reports what it got back)");

        Lines.Clear();
        var source = AddonLoader.LoadFile(Install("ToolkitMod", Paths.ModsDirectory));
        Check.That(source != null, "the file loads ([VerifyLoaderVersion(0, 6, 0, minimum)] and two [MelonGame]s are satisfied)");
        if (source == null)
        {
            foreach (var line in Lines)
                Report("      " + line.Severity + ": " + line.Text);
            return;
        }

        Frame(engine);
        Frame(engine);

        var journal = Journal("ToolkitMod", "ToolkitMod.Mod");
        Expect(journal, "melon-type", "Mod");
        Expect(journal, "games", "2");
        Expect(journal, "credits", "Somebody Else");
        Expect(journal, "semantic-version", "2.0");
        Expect(journal, "loader-is-0.7-or-later", "True");
        Expect(journal, "find-melon", "True");
        Expect(journal, "melon-from-stack", "True");
        Expect(journal, "assembly-of-member", "True");
        Expect(journal, "melons-in-assembly", "1");
        Expect(journal, "incompatibilities", "0");
        Expect(journal, "game", "Example Studio/Example Game 1.0.0");
        Expect(journal, "current-game-matches", "True");
        Expect(journal, "registered", "True");

        Expect(journal, "auto-patch-skipped", "1");
        Expect(journal, "manual-patch", "12");
        Expect(journal, "shielded-patch", "3");

        Expect(journal, "warning-callback", "Toolkit Mod|watch out");
        Expect(journal, "frame-order", "early,once,late", "early,late");

        Expect(journal, "delete-unsaved", "False");
        Expect(journal, "rename", "True");
        Expect(journal, "delete", "True");
        Expect(journal, "own-file", "[Toolkit] / Speed = 1.5 / Label = \"kept under a new name\"");
        Expect(journal, "own-file-after-edit", "[Toolkit] / Speed = 2.25 / Label = \"kept under a new name\" / Level = 6");
        Expect(journal, "lookup", "2.25,False,True");
        Expect(journal, "reflective-defaults", "1280,False,high");

        Expect(journal, "clamp", "10");
        Expect(journal, "plural", "melons,melon");
        Expect(journal, "bytes", "0102FF");
        Expect(journal, "type-name", "True,True");
        Expect(journal, "has-flag", "True");
        Expect(journal, "valid-types", "5");
        Expect(journal, "managed-dll", "True");
        Expect(journal, "pull-attribute", "Toolkit Mod");
        Expect(journal, "tuple", "seven");
        Expect(journal, "pastel", "ESC[38;2;1;2;3mhiESC[0m");
        Expect(journal, "pastel-hex", "ESC[38;2;10;11;12mhiESC[0m");
        Expect(journal, "platform-known", "True");
        Expect(journal, "domain", "True");
        Expect(journal, "folders", "Mods,Plugins,UserLibs");
        Expect(journal, "command-line", "True");
        Expect(journal, "sha256", "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD");
        Expect(journal, "sha256-missing-file", "True");
        Expect(journal, "loader-hash", "64");
        Expect(journal, "ini", "1024,windowed,True,False,0.5");

        Expect(journal, "sigscan", "1");
        Expect(journal, "sigscan-all", "2");
        Expect(journal, "sigscan-miss", "True");
        Expect(journal, "native-call", Platform.IsLinux ? "True" : "not attempted on this system");

        Expect(journal, "helper-init", "Toolkit Helper 1.0.0");
        Expect(journal, "helper-registered", "True,True");
        Expect(journal, "helper-findable", "True");
        Check.That(AddonRegistry.Find("Toolkit Helper") is KilnMod, "the melon registered by code is a Kiln addon like any other");
        Check.That(Lines.Any(line => line.Tag == "Toolkit Helper" && line.Text == "The helper is running."), "and logs under its own name");

        var shared = File.ReadAllText(Path.Combine(Paths.UserDataDirectory, "MelonPreferences.cfg")).Replace("\r\n", "\n");
        Check.That(shared.Contains("[Graphics]\nWidth = 1920\nFullscreen = false\nQuality = \"high\"\n"), "the reflective category was written to MelonPreferences.cfg");
        Check.That(!shared.Contains("[Toolkit]"), "and the category with its own file was not");
        Check.That(Lines.All(line => line.Severity != LogSeverity.Error), "nothing was logged as an error");

        // Taking a melon out again, the way Kiln or a mod manager would.
        AddonRegistry.Find("Toolkit Mod").Unload("the test is done with it");
        Expect(journal, "deinit", "registered:True");
        Check.Equal("on-unregister-event", journal.Last(), "its OnUnregister event fires after OnDeinitializeMelon");
        Check.That(AddonRegistry.Find("Toolkit Mod") == null, "and Kiln no longer lists it");
    }

    /// <summary>Checks the values a sample melon noted under <paramref name="key"/>, in order.</summary>
    private static void Expect(List<string> journal, string key, params string[] expected)
    {
        var noted = journal.Where(entry => entry.StartsWith(key + "=")).Select(entry => entry.Substring(key.Length + 1)).ToArray();
        Check.Equal(string.Join(" | ", expected), string.Join(" | ", noted), key);
    }

    private static void Frame(EngineDouble engine)
    {
        _frames++;
        Raise(KilnEvents.Update);
        engine.Frame();
    }

    private static void Shutdown(KilnAddon mod)
    {
        Check.Section("Shutdown");

        var journal = Journal("SampleMod", "SampleMod.Mod");
        Raise(KilnEvents.Quitting);
        Check.That(journal.Contains("quit:frames=" + _frames + ",event-frames=" + _frames), "OnApplicationQuit ran; OnUpdate and a MelonEvents.OnUpdate subscription each saw all " + _frames + " frames");

        // As Kiln.Loader.Shutdown does.
        Raise(KilnEvents.Quit);
        Internals.Call(typeof(KilnSettings), "Shutdown");
        Check.Equal("deinit", journal.Last(), "OnDeinitializeMelon is the last thing the mod hears");
        Check.Equal(1, journal.Count(entry => entry == "deinit"), "and it hears it once");
        Check.Equal("quit", Journal("SamplePlugin", "SamplePlugin.Plugin").Last(), "the plugin was told as well");
        Check.That(_console.Text.Contains("[Sample Plugin] The plugin says goodbye through the static logger."), "and its last line is tagged with its own name");
    }

    // ---- helpers -----------------------------------------------------------------------------------

    /// <summary>Copies a built sample into the game folder, the way a user installs a mod.</summary>
    private static string Install(string name, string folder)
    {
        var built = Paths.Join(_samples, name, BuildPaths.SampleFramework, name + ".dll");
        if (!File.Exists(built))
            throw new FileNotFoundException("Build the sample melons first (tests/MelonCompat/run.sh does).", built);

        var installed = Path.Combine(folder, name + ".dll");
        File.Copy(built, installed, true);
        return installed;
    }

    /// <summary>The list a sample melon keeps of what happened to it.</summary>
    private static List<string> Journal(string assemblyName, string typeName)
    {
        var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(candidate => candidate.GetName().Name == assemblyName);
        return (List<string>)assembly?.GetType(typeName, true).GetField("Journal").GetValue(null) ?? new List<string>();
    }

    private static void Raise(object signal, params object[] arguments) => Internals.Call(signal, "Raise", arguments);
}
