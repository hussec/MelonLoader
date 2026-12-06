using System.Globalization;

namespace Kiln.Bootstrap.Config;

/// <summary>
/// The launch options that override the configuration file. Each one is documented next to the
/// setting it changes in KilnConfig.
/// </summary>
internal static class LaunchOptions
{
    public const string Disable = "no-mods";
    public const string BaseDirectory = "kiln.basedir";

    private readonly record struct Switch(string Name, Action<KilnConfig> Apply);

    /// <summary>A value option reports false when the text it was given is unusable.</summary>
    private readonly record struct Setting(string Name, Func<KilnConfig, string, bool> Apply);

    private static readonly Switch[] Switches =
    [
        new("kiln.debug", c => c.Loader.Debug = true),
        new("kiln.captureplayerlogs", c => c.Loader.CapturePlayerLogs = true),
        new("kiln.forcequit", c => c.Loader.ForceQuit = true),
        new("quitfix", c => c.Loader.ForceQuit = true),
        new("kiln.waitfordebugger", c => c.Loader.WaitForDebugger = true),
        new("kiln.nosubfolders", c => c.Loader.ScanSubfolders = false),

        new("kiln.hideconsole", c => c.Console.Hidden = true),
        new("kiln.consoleontop", c => c.Console.AlwaysOnTop = true),
        new("kiln.keeptitle", c => c.Console.KeepTitle = true),
        new("kiln.hidewarnings", c => c.Console.HideWarnings = true),

        new("kiln.debugsuspend", c => c.MonoDebugger.Suspend = true),

        new("kiln.bleedingedgepatches", c => c.Unity.BleedingEdgePatches = true),
        new("kiln.keepnoisylogs", c => c.Unity.KeepNoisyLogs = true),

        new("kiln.il2cpp.regenerate", c => c.Il2Cpp.ForceRegenerate = true),
        new("kiln.il2cpp.offline", c => c.Il2Cpp.Offline = true),
        new("kiln.il2cpp.callanalyzer", c => c.Il2Cpp.CallAnalyzer = true),
        new("kiln.il2cpp.nativemethoddetector", c => c.Il2Cpp.NativeMethodDetector = true),
        new("kiln.il2cpp.keepoutput", c => c.Il2Cpp.KeepDumperOutput = true),
    ];

    private static readonly Setting[] Settings =
    [
        new("kiln.harmonyverbosity", (c, text) =>
        {
            if (!Enum.TryParse(text, ignoreCase: true, out KilnConfig.HarmonyVerbosity verbosity) || !Enum.IsDefined(verbosity))
                return false;
            c.Loader.HarmonyVerbosity = verbosity;
            return true;
        }),
        new("kiln.hostfxr", (c, text) => Assign(text, value => c.Loader.HostFxrPath = value)),

        new("kiln.maxlogs", (c, text) =>
        {
            if (!TryParseNumber(text, 0, int.MaxValue, out int count))
                return false;
            c.Logging.MaxFiles = count;
            return true;
        }),

        new("kiln.debugaddress", (c, text) => Assign(text, value => c.MonoDebugger.Address = value)),
        new("kiln.debugport", (c, text) =>
        {
            if (!TryParseNumber(text, 1, ushort.MaxValue, out int port))
                return false;
            c.MonoDebugger.Port = port;
            return true;
        }),

        new("kiln.unityversion", (c, text) => Assign(text, value => c.Unity.VersionOverride = value)),
        new("kiln.monosearchpath", (c, text) => Assign(text, value => c.Unity.MonoSearchPath = value)),

        new("kiln.il2cpp.regex", (c, text) => Assign(text, value => c.Il2Cpp.ObfuscationRegex = value)),
        new("kiln.il2cpp.dumper", (c, text) => Assign(text, value => c.Il2Cpp.DumperVersion = value)),
    ];

    /// <summary>Applies every option present on the command line and describes the ones it had to skip.</summary>
    public static void Apply(KilnConfig config, LaunchArguments arguments, List<string> complaints)
    {
        foreach (Switch option in Switches)
        {
            if (arguments.Has(option.Name))
                option.Apply(config);
        }

        foreach (Setting option in Settings)
        {
            if (!arguments.Has(option.Name))
                continue;

            if (!arguments.TryGetValue(option.Name, out string text))
                complaints.Add($"Launch option --{option.Name} needs a value and was ignored.");
            else if (!option.Apply(config, text))
                complaints.Add($"Launch option --{option.Name} was ignored: '{text}' is not a usable value.");
        }
    }

    private static bool Assign(string text, Action<string> store)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;
        store(text);
        return true;
    }

    private static bool TryParseNumber(string text, int minimum, int maximum, out int number)
        => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)
           && number >= minimum && number <= maximum;
}
