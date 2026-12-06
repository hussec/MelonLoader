using Kiln.Bootstrap.Config;
using Kiln.Bootstrap.Hooks;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;
using Kiln.Hosting;

namespace Kiln.Bootstrap;

/// <summary>
/// What happens once an entry point has established that this process is a Unity player:
/// decide whether Kiln should load at all, open the log, and lie in wait for the scripting runtime.
/// </summary>
internal static class Startup
{
    public static void Run()
    {
        try
        {
            // A game that restarts itself, or starts a second copy, inherits the environment.
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Bridge.ClaimedVariable)))
                return;

            LaunchArguments arguments = LaunchArguments.Current;
            if (arguments.Has(LaunchOptions.Disable))
                return;

            KilnConfig config = ConfigStore.Load(arguments);
            if (config.Loader.Disabled)
                return;

            ProcessEnvironment.Set(Bridge.ClaimedVariable, "1");
            OpenLog(config);

            StandardStreams.Protect();
            if (config.Loader.CapturePlayerLogs)
                PlayerLogMirror.Install();
            else
                StandardStreams.HideFromEngine();

            SymbolIntercept.Install();
        }
        catch (Exception problem)
        {
            // Too early, or too broken, for the log to be relied upon; the game goes on without Kiln.
            Log.Error($"Kiln could not start: {problem}");
        }
    }

    private static void OpenLog(KilnConfig config)
    {
        var problems = new List<string>();

        ConsoleSink? console = null;
        if (!config.Console.Hidden)
        {
#if WINDOWS
            console = WindowsConsole.Open(config.Console.AlwaysOnTop);
#else
            console = UnixConsole.Open();
#endif
        }

#if WINDOWS
        // After the console exists: creating one is what gives a windowed program standard handles.
        StandardStreams.Remember();
#endif

        string home = Path.Combine(config.BaseDirectory, Bridge.HomeFolder);
        LogFiles files = LogFiles.Open(home, config.Logging.MaxFiles, problems);

        Log.Verbose = config.Loader.Debug;
        LogWriter.Open(console, files, config.Console.HideWarnings);

        if (!files.Any)
            Log.Error("No log file could be created; messages will only appear on the console.");
        foreach (string problem in problems)
            Log.Warning(problem);
        foreach (string complaint in ConfigStore.Complaints)
            Log.Warning(complaint);

        Log.Detail($"Game: '{GameInfo.ExecutablePath}'");
        Log.Detail($"Base folder: '{config.BaseDirectory}'");
    }
}
