using System;
using System.Collections.Generic;

namespace MelonLoader;

/// <summary>
/// The game's command line as MelonLoader presents it: arguments meant for the loader apart from
/// everything else.
/// </summary>
public static class MelonLaunchOptions
{
    private const string LoaderPrefix = "kiln.";

    private static string[] _commandLine;
    private static bool _parsed;
    private static readonly Dictionary<string, string> External = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> Internal = new Dictionary<string, string>();

    /// <summary>
    /// Arguments that are not addressed to the loader, with their value or null. A mod reads its own
    /// switches from here.
    /// </summary>
    public static Dictionary<string, string> ExternalArguments
    {
        get
        {
            Parse();
            return External;
        }
    }

    /// <summary>Arguments addressed to the loader. Under Kiln those are the ones that start with "kiln.".</summary>
    public static Dictionary<string, string> InternalArguments
    {
        get
        {
            Parse();
            return Internal;
        }
    }

    public static string[] CommandLineArgs
    {
        get
        {
            if (_commandLine == null)
            {
                try { _commandLine = Environment.GetCommandLineArgs() ?? new string[0]; }
                catch (NotSupportedException) { _commandLine = new string[0]; }
            }
            return _commandLine;
        }
    }

    // Follows MelonLoader's reading of the command line, which mods depend on: a value is only
    // recognised in the "--name=value" form, and a bare word is recorded as a name without a value.
    // (Kiln's own LaunchArgs also accepts "--name value", so it cannot simply be reused here.)
    private static void Parse()
    {
        if (_parsed)
            return;
        _parsed = true;

        string[] args = CommandLineArgs;
        for (int i = 1; i < args.Length; i++)
        {
            string name = args[i];
            if (string.IsNullOrEmpty(name))
                continue;

            if (name.StartsWith("--"))
                name = name.Substring(2);
            else if (name.StartsWith("-"))
                name = name.Substring(1);
            else
            {
                External[name] = null;
                continue;
            }

            string value = null;
            int equals = name.IndexOf('=');
            if (equals >= 0)
            {
                value = name.Substring(equals + 1);
                name = name.Substring(0, equals);
            }

            var target = name.StartsWith(LoaderPrefix, StringComparison.OrdinalIgnoreCase) ? Internal : External;
            target[name] = string.IsNullOrEmpty(value) ? null : value;
        }
    }

    #region Obsolete

    [Obsolete("Use LoaderConfig.Current.Loader instead. This will be removed in a future update.", true)]
    public static class Core
    {
        [Obsolete("This option isn't used anymore. This will be removed in a future update.", true)]
        public enum LoadModeEnum
        {
            NORMAL,
            DEV,
            BOTH,
        }

        [Obsolete("This option isn't used anymore. It will always return NORMAL. This will be removed in a future update.", true)]
        public static LoadModeEnum LoadMode_Plugins => LoadModeEnum.NORMAL;

        [Obsolete("This option isn't used anymore. It will always return NORMAL. This will be removed in a future update.", true)]
        public static LoadModeEnum LoadMode_Mods => LoadModeEnum.NORMAL;

        [Obsolete("Use LoaderConfig.Current.Loader.ForceQuit instead. This will be removed in a future update.", true)]
        public static bool QuitFix => LoaderConfig.Current.Loader.ForceQuit;

        [Obsolete("Use LoaderConfig.Current.Loader.DisableStartScreen instead. This will be removed in a future update.", true)]
        public static bool StartScreen => !LoaderConfig.Current.Loader.DisableStartScreen;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.VersionOverride instead. This will be removed in a future update.", true)]
        public static string UnityVersion => LoaderConfig.Current.UnityEngine.VersionOverride;

        [Obsolete("Use LoaderConfig.Current.Loader.DebugMode instead. This will be removed in a future update.", true)]
        public static bool IsDebug => LoaderConfig.Current.Loader.DebugMode;

        [Obsolete("Use LoaderConfig.Current.Loader.LaunchDebugger instead. This will be removed in a future update.", true)]
        public static bool UserWantsDebugger => LoaderConfig.Current.Loader.LaunchDebugger;
    }

    [Obsolete("Use LoaderConfig.Current.Console instead. This will be removed in a future update.", true)]
    public static class Console
    {
        [Obsolete("Use LoaderConfig.CoreConfig.LoaderTheme instead. This will be removed in a future update.", true)]
        public enum DisplayMode
        {
            NORMAL,
            MAGENTA,
            RAINBOW,
            RANDOMRAINBOW,
            LEMON,
        }

        [Obsolete("Use LoaderConfig.Current.Loader.Theme instead. This will be removed in a future update.", true)]
        public static DisplayMode Mode => (DisplayMode)LoaderConfig.Current.Loader.Theme;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.DisableConsoleLogCleaner instead. This will be removed in a future update.", true)]
        public static bool CleanUnityLogs => !LoaderConfig.Current.UnityEngine.DisableConsoleLogCleaner;

        [Obsolete("Use LoaderConfig.Current.Console.DontSetTitle instead. This will be removed in a future update.", true)]
        public static bool ShouldSetTitle => !LoaderConfig.Current.Console.DontSetTitle;

        [Obsolete("Use LoaderConfig.Current.Console.AlwaysOnTop instead. This will be removed in a future update.", true)]
        public static bool AlwaysOnTop => LoaderConfig.Current.Console.AlwaysOnTop;

        [Obsolete("Use LoaderConfig.Current.Console.Hide instead. This will be removed in a future update.", true)]
        public static bool ShouldHide => LoaderConfig.Current.Console.Hide;

        [Obsolete("Use LoaderConfig.Current.Console.HideWarnings instead. This will be removed in a future update.", true)]
        public static bool HideWarnings => LoaderConfig.Current.Console.HideWarnings;
    }

    [Obsolete("Use LoaderConfig.Current.UnityEngine instead. This will be removed in a future update.", true)]
    public static class Cpp2IL
    {
        [Obsolete("Use LoaderConfig.Current.UnityEngine.EnableCpp2ILCallAnalyzer instead. This will be removed in a future update.", true)]
        public static bool CallAnalyzer => LoaderConfig.Current.UnityEngine.EnableCpp2ILCallAnalyzer;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.EnableCpp2ILNativeMethodDetector instead. This will be removed in a future update.", true)]
        public static bool NativeMethodDetector => LoaderConfig.Current.UnityEngine.EnableCpp2ILNativeMethodDetector;
    }

    [Obsolete("Use LoaderConfig.Current.UnityEngine instead. This will be removed in a future update.", true)]
    public static class Il2CppAssemblyGenerator
    {
        [Obsolete("Use LoaderConfig.Current.UnityEngine.ForceRegeneration instead. This will be removed in a future update.", true)]
        public static bool ForceRegeneration => LoaderConfig.Current.UnityEngine.ForceRegeneration;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.ForceOfflineGeneration instead. This will be removed in a future update.", true)]
        public static bool OfflineMode => LoaderConfig.Current.UnityEngine.ForceOfflineGeneration;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.ForceIl2CppDumperVersion instead. This will be removed in a future update.", true)]
        public static string ForceVersion_Dumper => LoaderConfig.Current.UnityEngine.ForceIl2CppDumperVersion;

        [Obsolete("Use LoaderConfig.Current.UnityEngine.ForceGeneratorRegex instead. This will be removed in a future update.", true)]
        public static string ForceRegex => LoaderConfig.Current.UnityEngine.ForceGeneratorRegex;
    }

    [Obsolete("Use LoaderConfig.Logs instead. This will be removed in a future update.", true)]
    public static class Logger
    {
        [Obsolete("Use LoaderConfig.Current.Logs.MaxLogs instead. This will be removed in a future update.", true)]
        public static int MaxLogs => (int)LoaderConfig.Current.Logs.MaxLogs;

        [Obsolete("This option isn't used anymore. It will always return 10. This will be removed in a future update.", true)]
        public static int MaxWarnings => 10;

        [Obsolete("This option isn't used anymore. It will always return 10. This will be removed in a future update.", true)]
        public static int MaxErrors => 10;
    }

    #endregion
}
