using System;
using System.Runtime.InteropServices;

namespace Kiln.Il2CppGenerator.Tools;

/// <summary>
/// While one of these is alive, the console window's close button is greyed out (Windows only).
/// Closing the console kills the game on the spot, and doing that half-way through generation leaves
/// a partial set of assemblies behind. On other systems there is no console window of ours to guard.
/// </summary>
internal sealed class ConsoleCloseGuard : IDisposable
{
    private const uint CloseCommand = 0xF060;   // SC_CLOSE
    private const uint ByCommand = 0x0;         // MF_BYCOMMAND
    private const uint Enabled = 0x0;           // MF_ENABLED
    private const uint Greyed = 0x1;            // MF_GRAYED
    private const uint Disabled = 0x2;          // MF_DISABLED

    private IntPtr _menu;

    public ConsoleCloseGuard()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var console = GetConsoleWindow();
        if (console == IntPtr.Zero)
            return; // No console at all (console.hidden), so nothing to protect.

        _menu = GetSystemMenu(console, false);
        if (_menu != IntPtr.Zero)
            EnableMenuItem(_menu, CloseCommand, ByCommand | Disabled | Greyed);
    }

    public void Dispose()
    {
        if (_menu == IntPtr.Zero)
            return;

        EnableMenuItem(_menu, CloseCommand, ByCommand | Enabled);
        _menu = IntPtr.Zero;
    }

    [DllImport("kernel32")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32")]
    private static extern IntPtr GetSystemMenu(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool revert);

    [DllImport("user32")]
    private static extern int EnableMenuItem(IntPtr menu, uint item, uint flags);
}
