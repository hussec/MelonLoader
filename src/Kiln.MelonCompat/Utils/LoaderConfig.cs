using System;
using Kiln;

namespace MelonLoader;

/// <summary>
/// A read-only picture of the loader's configuration in MelonLoader's shape, taken from
/// <c>KilnConfig.Active</c> when first asked for.
/// </summary>
/// <remarks>
/// Options that Kiln does not have report the value that describes Kiln's behaviour; each of those is
/// noted on the property. Changing a value here would change nothing, which is why none can be set.
/// </remarks>
public class LoaderConfig
{
    private static LoaderConfig _current;

    public static LoaderConfig Current => _current ??= From(KilnConfig.Active);

    public CoreConfig Loader { get; internal set; } = new CoreConfig();
    public ConsoleConfig Console { get; internal set; } = new ConsoleConfig();
    public LogsConfig Logs { get; internal set; } = new LogsConfig();
    public MonoDebugServerConfig MonoDebugServer { get; internal set; } = new MonoDebugServerConfig();
    public UnityEngineConfig UnityEngine { get; internal set; } = new UnityEngineConfig();

    private static LoaderConfig From(KilnConfig kiln)
    {
        return new LoaderConfig
        {
            Loader = new CoreConfig
            {
                BaseDirectory = Paths.BaseDirectory ?? kiln.BaseDirectory,
                Disable = kiln.Loader.Disabled,
                DebugMode = kiln.Loader.Debug,
                CapturePlayerLogs = kiln.Loader.CapturePlayerLogs,
                HarmonyLogLevel = Translate(kiln.Loader.HarmonyVerbosity),
                ForceQuit = kiln.Loader.ForceQuit,
                LaunchDebugger = kiln.Loader.WaitForDebugger,
                DisableSubFolderLoad = !kiln.Loader.ScanSubfolders,
                HostFXRPathOverride = kiln.Loader.HostFxrPath,
            },
            Console = new ConsoleConfig
            {
                Hide = kiln.Console.Hidden,
                AlwaysOnTop = kiln.Console.AlwaysOnTop,
                DontSetTitle = kiln.Console.KeepTitle,
                HideWarnings = kiln.Console.HideWarnings,
            },
            Logs = new LogsConfig
            {
                MaxLogs = (uint)Math.Max(0, kiln.Logging.MaxFiles),
            },
            MonoDebugServer = new MonoDebugServerConfig
            {
                DebugSuspend = kiln.MonoDebugger.Suspend,
                DebugIpAddress = kiln.MonoDebugger.Address,
                DebugPort = (uint)Math.Max(0, kiln.MonoDebugger.Port),
            },
            UnityEngine = new UnityEngineConfig
            {
                VersionOverride = kiln.Unity.VersionOverride,
                MonoSearchPathOverride = kiln.Unity.MonoSearchPath,
                MBEPatch = kiln.Unity.BleedingEdgePatches,
                DisableConsoleLogCleaner = kiln.Unity.KeepNoisyLogs,
                ForceRegeneration = kiln.Il2Cpp.ForceRegenerate,
                ForceOfflineGeneration = kiln.Il2Cpp.Offline,
                ForceGeneratorRegex = kiln.Il2Cpp.ObfuscationRegex,
                ForceIl2CppDumperVersion = kiln.Il2Cpp.DumperVersion,
                EnableCpp2ILCallAnalyzer = kiln.Il2Cpp.CallAnalyzer,
                EnableCpp2ILNativeMethodDetector = kiln.Il2Cpp.NativeMethodDetector,
                KeepCpp2ILOutput = kiln.Il2Cpp.KeepDumperOutput,
            },
        };
    }

    // The two enums list the same levels in a different order, so they are matched by meaning.
    private static CoreConfig.HarmonyLogVerbosity Translate(KilnConfig.HarmonyVerbosity level)
    {
        switch (level)
        {
            case KilnConfig.HarmonyVerbosity.None: return CoreConfig.HarmonyLogVerbosity.None;
            case KilnConfig.HarmonyVerbosity.Error: return CoreConfig.HarmonyLogVerbosity.Error;
            case KilnConfig.HarmonyVerbosity.Info: return CoreConfig.HarmonyLogVerbosity.Info;
            case KilnConfig.HarmonyVerbosity.Debug: return CoreConfig.HarmonyLogVerbosity.Debug;
            case KilnConfig.HarmonyVerbosity.IL: return CoreConfig.HarmonyLogVerbosity.IL;
            default: return CoreConfig.HarmonyLogVerbosity.Warn;
        }
    }

    public class CoreConfig
    {
        public bool Disable { get; internal set; }
        public bool DebugMode { get; internal set; }
        public bool CapturePlayerLogs { get; internal set; }
        public HarmonyLogVerbosity HarmonyLogLevel { get; internal set; } = HarmonyLogVerbosity.Warn;
        public bool ForceQuit { get; internal set; }

        /// <summary>Always true: Kiln has no start screen.</summary>
        public bool DisableStartScreen { get; internal set; } = true;

        public bool LaunchDebugger { get; internal set; }

        /// <summary>Always <see cref="LoaderTheme.Normal"/>: Kiln has no console themes.</summary>
        public LoaderTheme Theme { get; internal set; }

        public string BaseDirectory { get; internal set; }
        public bool DisableSubFolderLoad { get; internal set; }

        /// <summary>Always true: Kiln does not read MelonLoader's per-folder manifests.</summary>
        public bool DisableSubFolderManifest { get; internal set; } = true;

        public string HostFXRPathOverride { get; internal set; } = "";

        public enum LoaderTheme
        {
            Normal,
            Magenta,
            Rainbow,
            RandomRainbow,
            Lemon,
        }

        public enum HarmonyLogVerbosity
        {
            None,
            Info,
            Warn,
            Error,
            Debug,
            IL,
        }
    }

    public class ConsoleConfig
    {
        public bool Hide { get; internal set; }
        public bool AlwaysOnTop { get; internal set; }
        public bool DontSetTitle { get; internal set; }
        public bool HideWarnings { get; internal set; }
    }

    public class LogsConfig
    {
        public uint MaxLogs { get; internal set; } = 10;
    }

    public class MonoDebugServerConfig
    {
        public bool DebugSuspend { get; internal set; }
        public string DebugIpAddress { get; internal set; } = "127.0.0.1";
        public uint DebugPort { get; internal set; } = 55555;
    }

    public class UnityEngineConfig
    {
        public string VersionOverride { get; internal set; } = "";
        public bool DisableConsoleLogCleaner { get; internal set; }
        public string MonoSearchPathOverride { get; internal set; } = "";
        public bool ForceOfflineGeneration { get; internal set; }
        public string ForceGeneratorRegex { get; internal set; } = "";
        public string ForceIl2CppDumperVersion { get; internal set; } = "";
        public bool ForceRegeneration { get; internal set; }
        public bool MBEPatch { get; internal set; }
        public bool EnableCpp2ILCallAnalyzer { get; internal set; }
        public bool EnableCpp2ILNativeMethodDetector { get; internal set; }
        public bool KeepCpp2ILOutput { get; internal set; }
    }
}
