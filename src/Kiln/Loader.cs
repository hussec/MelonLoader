using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Kiln.Components;
using Kiln.Engine;
using Kiln.Events;
using Kiln.Game;
using Kiln.Hosting;
using Kiln.Logging;
using Kiln.Modding;
using Kiln.Resolving;
using Kiln.Runtime;
using Kiln.Settings;

namespace Kiln;

/// <summary>
/// The start-up and shutdown sequence. Two phases, because two different moments matter:
/// <see cref="Initialise"/> runs as soon as the game's runtime exists (plugins load here), and
/// <see cref="Start"/> runs once the engine is alive (mods load here).
/// </summary>
internal static class Loader
{
    /// <summary>Harmony instance for patches Kiln itself applies.</summary>
    internal static HarmonyLib.Harmony Harmony { get; private set; }

    private static bool _started;
    private static bool _shutDown;

    internal static void Initialise()
    {
        var config = KilnConfig.Active;
        Paths.Initialise(config);

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Core.Error("Unhandled exception" + (args.IsTerminating ? " (the game is going down)" : "") + ":", args.ExceptionObject as Exception);

        // Harmony picks its native detour backend the first time it is touched, so anything that has to
        // steer that choice goes first.
        RuntimePatches.BeforeHarmony();
        HarmonyLog.Install(config.Loader.HarmonyVerbosity);
        Harmony = new HarmonyLib.Harmony(KilnInfo.Name);

        AssemblyProbe.Install();
        AssemblyProbe.AddDirectory(Paths.RuntimeDirectory);
        AssemblyProbe.AddDirectory(Path.Combine(Paths.RuntimeDirectory, "Extensions"));

        GameInfo.Detect();
        PrintHeader();
        ConsoleTitle.Set(KilnInfo.Banner + " - " + GameInfo.Name + (GameInfo.Version == GameInfo.Unknown ? "" : " " + GameInfo.Version));

#if NET6_0_OR_GREATER
        if (config.Loader.WaitForDebugger)
            WaitForDebugger();

        // Il2CppInterop reads its method databases from wherever this points.
        Environment.SetEnvironmentVariable("IL2CPP_INTEROP_DATABASES_LOCATION", Paths.InteropAssembliesDirectory);
        AssemblyProbe.AddDirectory(Paths.InteropAssembliesDirectory);
#endif

        RuntimePatches.AfterHarmony();
        KilnSettings.Initialise();
        LoadExtensions();

        AddonLoader.LoadUserLibs();
        AddonLoader.LoadStage(AddonKind.Plugin);
        AddonLoader.PatchPlugins();
        KilnEvents.PreInitialise.Raise();

#if !NET6_0_OR_GREATER
        // Nothing calls us back when the engine is ready on Mono, so we watch for it ourselves.
        MonoStartTrigger.Arm();
#endif
    }

    internal static void Start()
    {
        if (_started)
            return;
        _started = true;

        KilnEvents.GameStarting.Raise();

#if NET6_0_OR_GREATER
        if (!GenerateInteropAssemblies())
        {
            Log.Core.Error("The interop assemblies could not be prepared, so mods cannot load. The game will continue unmodded.");
            return;
        }
#endif

        KilnEvents.ModsLoading.Raise();
        AddonLoader.LoadStage(AddonKind.Mod);

        KilnEvents.EngineConnecting.Raise();

#if NET6_0_OR_GREATER
        Interop.Il2CppRuntime.Start();
#endif

        if (!EngineLink.Connect())
        {
            Log.Core.Error("Without an engine connection, mods will not receive frame or scene events.");
        }
        else
        {
            var notice = "This game is running with mods loaded by " + KilnInfo.Banner + ". Please do not send bug reports from this session to the game's developers.";
            EngineLink.Bridge.WriteEngineLog(notice);
        }

        // Game types are only patchable now: on Il2Cpp the interop runtime has just come up.
        AddonLoader.OpenPatching();

        KilnEvents.Started.Raise();
        AddonLoader.MarkStarted();
    }

    internal static void Shutdown()
    {
        if (_shutDown)
            return;
        _shutDown = true;

        Log.Core.Debug("The game is closing.");
        KilnEvents.Quit.Raise();
        KilnSettings.Shutdown();

        try
        {
            Harmony?.UnpatchSelf();
            RuntimePatches.Shutdown();
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Problem while unwinding patches: " + failure.Message);
        }

        if (KilnConfig.Active.Loader.ForceQuit)
        {
            // Give the log a moment to reach the disk before pulling the plug.
            Thread.Sleep(200);
            Process.GetCurrentProcess().Kill();
        }
    }

    private static void LoadExtensions()
    {
        var folder = Path.Combine(Paths.RuntimeDirectory, "Extensions");
        if (!Directory.Exists(folder))
            return;

        var files = Directory.GetFiles(folder, "*.dll");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            // An Extensions folder also holds the libraries extensions depend on; only some files are extensions.
            if (!DeclaresComponent(file))
                continue;

            var extension = ComponentLoader.Load<IKilnExtension>(file);
            if (extension == null)
                continue;

            try
            {
                extension.Attach();
                Log.Core.Debug("Extension attached: " + Path.GetFileName(file));
            }
            catch (Exception failure)
            {
                Log.Core.Error("Extension " + Path.GetFileName(file) + " failed to attach:", failure);
            }
        }
    }

    /// <summary>Checks for the component marker without loading the file into the process.</summary>
    private static bool DeclaresComponent(string path)
    {
        try
        {
            using (var definition = Mono.Cecil.AssemblyDefinition.ReadAssembly(path))
            {
                foreach (var attribute in definition.CustomAttributes)
                    if (attribute.AttributeType.FullName == typeof(KilnComponentAttribute).FullName)
                        return true;
            }
        }
        catch (Exception)
        {
            // Native or damaged file: not an extension either way.
        }
        return false;
    }

#if NET6_0_OR_GREATER
    private static bool GenerateInteropAssemblies()
    {
        var path = Paths.Join(Paths.DependenciesDirectory, "Il2CppGenerator", "Kiln.Il2CppGenerator.dll");
        var generator = ComponentLoader.Load<IInteropGenerator>(path);
        if (generator == null)
            return false;

        try
        {
            return generator.Run();
        }
        catch (Exception failure)
        {
            Log.Core.Error("The interop assembly generator crashed:", failure);
            return false;
        }
    }

    private static void WaitForDebugger()
    {
        Log.Core.Info("Waiting for a debugger to attach (loader.wait_for_debugger is on)...");
#if WINDOWS
        Debugger.Launch();
#endif
        while (!Debugger.IsAttached)
            Thread.Sleep(100);
        Log.Core.Info("Debugger attached; continuing.");
    }
#endif

    private static void PrintHeader()
    {
        var log = Log.Core;
        log.Blank();
        Log.Rule();
        log.Info(Argb.Brand, KilnInfo.Banner);
        log.Info("System:  " + Platform.OsDescription + " (" + Platform.Architecture + ")");
        Log.Rule();
        log.Info("Game:    " + GameInfo.Name + " " + GameInfo.Version);
        log.Info("Studio:  " + GameInfo.Developer);
        log.Info("Engine:  Unity " + GameInfo.EngineVersion + ", " + DescribeBackend());
        Log.Rule();
        log.Info("Base folder:  " + Paths.BaseDirectory);
        log.Info("Game folder:  " + Paths.GameDirectory);
        log.Info("Game data:    " + Paths.GameDataDirectory);

        if (LaunchArgs.All.Count > 0)
        {
            log.Info("Launch options:");
            foreach (var option in LaunchArgs.All)
                log.Info(option.Value == null ? "  --" + option.Key : "  --" + option.Key + " = " + option.Value);
        }

        Log.Rule();
        log.Blank();
    }

    private static string DescribeBackend()
    {
        if (Platform.IsIl2Cpp)
            return "Il2Cpp";
        return Platform.IsLegacyMono ? "Mono (legacy)" : "Mono";
    }
}
