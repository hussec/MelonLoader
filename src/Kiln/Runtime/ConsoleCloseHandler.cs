#if WINDOWS
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Kiln.Events;
using Kiln.Logging;

namespace Kiln.Runtime;

/// <summary>
/// Gives the loader a chance to shut down properly when the user closes the console window. Windows
/// treats that as "kill the process": no quit event reaches the engine, so settings would go unsaved
/// and mods would never hear that the game ended. The system does wait for console control handlers
/// first, though, so ours holds the door while the main thread runs the normal shutdown.
/// </summary>
internal static class ConsoleCloseHandler
{
    private const int CloseEvent = 2;

    // Windows ends the process about five seconds after a close request whatever the handler does;
    // waiting any longer than this would only look like a hang.
    private const int PatienceMilliseconds = 4500;
    private const int PollMilliseconds = 100;

    // Held in a field because Windows keeps the function pointer for the life of the process.
    private static readonly ControlHandler Handler = OnControlEvent;

    private static volatile bool _closeRequested;

    internal static void Install()
    {
        if (!SetConsoleCtrlHandler(Handler, true))
            throw new InvalidOperationException("Windows refused the console control handler (error " + Marshal.GetLastWin32Error() + ").");

        // Last in line, so every mod has had its frame before the loader goes away underneath it.
        KilnEvents.Update.Subscribe(OnUpdate, int.MaxValue);
    }

    /// <summary>Runs on a thread Windows creates for the purpose.</summary>
    private static bool OnControlEvent(int controlType)
    {
        if (controlType == CloseEvent)
        {
            _closeRequested = true;
            for (var waited = 0; _closeRequested && waited < PatienceMilliseconds; waited += PollMilliseconds)
                Thread.Sleep(PollMilliseconds);
        }

        // Reporting every event as handled also keeps a stray Ctrl+C in the console from ending the game.
        return true;
    }

    private static void OnUpdate()
    {
        if (!_closeRequested)
            return;

        try
        {
            Loader.Shutdown();
        }
        catch (Exception failure)
        {
            Log.Core.Error("Something went wrong while shutting down after the console was closed:", failure);
        }
        finally
        {
            // Releases the handler thread, and with it the process.
            _closeRequested = false;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool ControlHandler(int controlType);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleCtrlHandler(ControlHandler handler, [MarshalAs(UnmanagedType.Bool)] bool add);
}
#endif
