#nullable disable
using System;
using Tomlet;
using Tomlet.Attributes;

namespace Kiln;

/// <summary>
/// Loader settings. The bootstrap reads them from <c>UserData/Kiln.cfg</c>, applies launch options on top,
/// and hands the result to the managed core. Mods can read <see cref="Active"/> but cannot change it.
/// </summary>
public sealed class KilnConfig
{
    public const string FileName = "Kiln.cfg";

    /// <summary>The configuration in force for this process.</summary>
    public static KilnConfig Active { get; internal set; } = new KilnConfig();

    /// <summary>Directory holding Mods, Plugins, UserData and the Kiln folder. Normally the game directory.</summary>
    [TomlNonSerialized]
    public string BaseDirectory { get; internal set; } = "";

    [TomlProperty("loader")]
    public LoaderSection Loader { get; internal set; } = new LoaderSection();

    [TomlProperty("console")]
    public ConsoleSection Console { get; internal set; } = new ConsoleSection();

    [TomlProperty("logging")]
    public LoggingSection Logging { get; internal set; } = new LoggingSection();

    [TomlProperty("mono_debugger")]
    public MonoDebuggerSection MonoDebugger { get; internal set; } = new MonoDebuggerSection();

    [TomlProperty("unity")]
    public UnitySection Unity { get; internal set; } = new UnitySection();

    [TomlProperty("il2cpp")]
    public Il2CppSection Il2Cpp { get; internal set; } = new Il2CppSection();

    public enum HarmonyVerbosity
    {
        None,
        Error,
        Warn,
        Info,
        Debug,
        IL,
    }

    public sealed class LoaderSection
    {
        [TomlProperty("disabled")]
        [TomlPrecedingComment("Turns Kiln off without uninstalling it. Launch option: --no-mods")]
        public bool Disabled { get; internal set; }

        [TomlProperty("debug")]
        [TomlPrecedingComment("Verbose diagnostics, and a debugger server on Mono games. Launch option: --kiln.debug")]
        public bool Debug { get; internal set; }

        [TomlProperty("capture_player_logs")]
        [TomlPrecedingComment("Copy the Unity player log into Kiln's log, even when the game silences it. Can be noisy. Launch option: --kiln.captureplayerlogs")]
        public bool CapturePlayerLogs { get; internal set; }

        [TomlProperty("harmony_verbosity")]
        [TomlPrecedingComment("Most detailed Harmony message to keep: \"None\", \"Error\", \"Warn\", \"Info\", \"Debug\" or \"IL\". Launch option: --kiln.harmonyverbosity=<name>")]
        public HarmonyVerbosity HarmonyVerbosity { get; internal set; } = HarmonyVerbosity.Warn;

        [TomlProperty("force_quit")]
        [TomlPrecedingComment("Kill the process once shutdown has finished. Only for games that hang on exit. Launch option: --kiln.forcequit")]
        public bool ForceQuit { get; internal set; }

        [TomlProperty("wait_for_debugger")]
        [TomlPrecedingComment("Il2Cpp games only: pause start-up until a .NET debugger attaches. Launch option: --kiln.waitfordebugger")]
        public bool WaitForDebugger { get; internal set; }

        [TomlProperty("scan_subfolders")]
        [TomlPrecedingComment("Also load mods and plugins from folders inside Mods/ and Plugins/. Launch option to turn off: --kiln.nosubfolders")]
        public bool ScanSubfolders { get; internal set; } = true;

        [TomlProperty("hostfxr_path")]
        [TomlPrecedingComment("Il2Cpp games only: use this hostfxr library (or .NET install folder) instead of searching. Launch option: --kiln.hostfxr=<path>")]
        public string HostFxrPath { get; internal set; } = "";
    }

    public sealed class ConsoleSection
    {
        [TomlProperty("hidden")]
        [TomlPrecedingComment("Do not open a console window. Launch option: --kiln.hideconsole")]
        public bool Hidden { get; internal set; }

        [TomlProperty("always_on_top")]
        [TomlPrecedingComment("Keep the console window above other windows. Launch option: --kiln.consoleontop")]
        public bool AlwaysOnTop { get; internal set; }

        [TomlProperty("keep_title")]
        [TomlPrecedingComment("Leave the console window title alone. Launch option: --kiln.keeptitle")]
        public bool KeepTitle { get; internal set; }

        [TomlProperty("hide_warnings")]
        [TomlPrecedingComment("Do not print warnings to the console (they are still written to the log file). Launch option: --kiln.hidewarnings")]
        public bool HideWarnings { get; internal set; }
    }

    public sealed class LoggingSection
    {
        [TomlProperty("max_files")]
        [TomlPrecedingComment("How many dated log files to keep in Kiln/Logs. 0 keeps them all. Launch option: --kiln.maxlogs=<count>")]
        public int MaxFiles { get; internal set; } = 10;
    }

    public sealed class MonoDebuggerSection
    {
        [TomlProperty("suspend")]
        [TomlPrecedingComment("Hold the game at start-up until a debugger connects (needs debug = true). Launch option: --kiln.debugsuspend")]
        public bool Suspend { get; internal set; }

        [TomlProperty("address")]
        [TomlPrecedingComment("Address the Mono debugger server listens on. Launch option: --kiln.debugaddress=<ip>")]
        public string Address { get; internal set; } = "127.0.0.1";

        [TomlProperty("port")]
        [TomlPrecedingComment("Port the Mono debugger server listens on. Launch option: --kiln.debugport=<port>")]
        public int Port { get; internal set; } = 55555;
    }

    public sealed class UnitySection
    {
        [TomlProperty("version_override")]
        [TomlPrecedingComment("Use this engine version instead of the detected one, e.g. \"2021.3.16f1\". Launch option: --kiln.unityversion=<version>")]
        public string VersionOverride { get; internal set; } = "";

        [TomlProperty("mono_search_path")]
        [TomlPrecedingComment("Extra folders Mono searches for core libraries before the game's own, separated like PATH. Launch option: --kiln.monosearchpath=<paths>")]
        public string MonoSearchPath { get; internal set; } = "";

        [TomlProperty("bleeding_edge_patches")]
        [TomlPrecedingComment("Newer Mono games only: put Kiln's bundled framework libraries ahead of the game's. Launch option: --kiln.bleedingedgepatches")]
        public bool BleedingEdgePatches { get; internal set; }

        [TomlProperty("keep_noisy_logs")]
        [TomlPrecedingComment("Il2Cpp games only: leave Unity's own console logging switched on. Launch option: --kiln.keepnoisylogs")]
        public bool KeepNoisyLogs { get; internal set; }
    }

    public sealed class Il2CppSection
    {
        [TomlProperty("force_regenerate")]
        [TomlPrecedingComment("Rebuild the interop assemblies on every launch. Launch option: --kiln.il2cpp.regenerate")]
        public bool ForceRegenerate { get; internal set; }

        [TomlProperty("offline")]
        [TomlPrecedingComment("Never contact the network while generating; use only what is already cached. Launch option: --kiln.il2cpp.offline")]
        public bool Offline { get; internal set; }

        [TomlProperty("obfuscation_regex")]
        [TomlPrecedingComment("Regular expression that matches obfuscated names in this game. Launch option: --kiln.il2cpp.regex=<pattern>")]
        public string ObfuscationRegex { get; internal set; } = "";

        [TomlProperty("dumper_version")]
        [TomlPrecedingComment("Pin the Cpp2IL release used to dump the game. Launch option: --kiln.il2cpp.dumper=<version>")]
        public string DumperVersion { get; internal set; } = "";

        [TomlProperty("call_analyzer")]
        [TomlPrecedingComment("Run Cpp2IL's call analyser while dumping. Launch option: --kiln.il2cpp.callanalyzer")]
        public bool CallAnalyzer { get; internal set; }

        [TomlProperty("native_method_detector")]
        [TomlPrecedingComment("Run Cpp2IL's native method detector while dumping. Launch option: --kiln.il2cpp.nativemethoddetector")]
        public bool NativeMethodDetector { get; internal set; }

        [TomlProperty("keep_dumper_output")]
        [TomlPrecedingComment("Keep Cpp2IL's intermediate assemblies instead of deleting them. Launch option: --kiln.il2cpp.keepoutput")]
        public bool KeepDumperOutput { get; internal set; }
    }

    // ---- hand-off between the bootstrap and the managed core --------------------------------
    //
    // The bootstrap owns the configuration. It passes the effective values across as text:
    // the base directory on the first line, the TOML document after it.

#if NET
    // Tomlet reads these types through reflection. The bootstrap, the only ahead-of-time compiled
    // user, keeps them alive with a trimmer descriptor, and its smoke test covers the round trip.
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050")]
#endif
    internal string ToHandoff()
        => BaseDirectory + "\n" + TomletMain.TomlStringFrom(this);

#if NET
    // Tomlet reads these types through reflection. The bootstrap, the only ahead-of-time compiled
    // user, keeps them alive with a trimmer descriptor, and its smoke test covers the round trip.
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050")]
#endif
    internal static KilnConfig FromHandoff(string handoff)
    {
        if (string.IsNullOrEmpty(handoff))
            return new KilnConfig();

        var split = handoff.IndexOf('\n');
        var directory = split < 0 ? handoff : handoff.Substring(0, split);
        var toml = split < 0 ? "" : handoff.Substring(split + 1);

        KilnConfig config = null;
        if (toml.Trim().Length != 0)
            config = TomletMain.To<KilnConfig>(new TomlParser().Parse(toml));

        config ??= new KilnConfig();
        config.BaseDirectory = directory;
        return config;
    }
}
