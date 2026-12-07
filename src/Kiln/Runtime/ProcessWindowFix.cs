#if WINDOWS
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Kiln.Runtime;

/// <summary>
/// Gives <see cref="Process.MainWindowHandle"/> and <see cref="Process.MainWindowTitle"/> working
/// implementations. Unity's Mono never implemented them (the handle is always zero), and mods that
/// want the game window - to embed an overlay, restore focus or read its size - reach for these two
/// properties first. The search below is the one the desktop framework performs.
///
/// Modern .NET does implement both, but remembers its first answer - which is "no window" for anyone
/// who asked before the game had opened one. Answering afresh every time avoids that as well.
/// </summary>
internal static class ProcessWindowFix
{
    private const uint GetOwner = 4;

    internal static void Install()
    {
        var harmony = Loader.Harmony;
        harmony.Patch(Lookup.Getter(typeof(Process), nameof(Process.MainWindowHandle)),
            prefix: Lookup.Patch(typeof(ProcessWindowFix), nameof(AnswerHandle)));
        harmony.Patch(Lookup.Getter(typeof(Process), nameof(Process.MainWindowTitle)),
            prefix: Lookup.Patch(typeof(ProcessWindowFix), nameof(AnswerTitle)));
    }

    private static bool AnswerHandle(Process __instance, ref IntPtr __result)
    {
        __result = FindMainWindow(__instance.Id);
        return false;
    }

    private static bool AnswerTitle(Process __instance, ref string __result)
    {
        var window = FindMainWindow(__instance.Id);
        __result = window == IntPtr.Zero ? string.Empty : ReadTitle(window);
        return false;
    }

    /// <summary>A process's main window is its first visible top-level window that no other window owns.</summary>
    private static IntPtr FindMainWindow(int processId)
    {
        var found = IntPtr.Zero;

        EnumWindowsCallback visit = (window, _) =>
        {
            GetWindowThreadProcessId(window, out var owner);
            if (owner != processId || GetWindow(window, GetOwner) != IntPtr.Zero || !IsWindowVisible(window))
                return true;

            found = window;
            return false;
        };

        EnumWindows(visit, IntPtr.Zero);
        GC.KeepAlive(visit);
        return found;
    }

    private static string ReadTitle(IntPtr window)
    {
        var length = GetWindowTextLengthW(window);
        if (length <= 0)
            return string.Empty;

        var text = new StringBuilder(length + 1);
        GetWindowTextW(window, text, text.Capacity);
        return text.ToString();
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr state);

    [DllImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr state);

    [DllImport("user32")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

    [DllImport("user32")]
    private static extern IntPtr GetWindow(IntPtr window, uint relationship);

    [DllImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32")]
    private static extern int GetWindowTextLengthW(IntPtr window);

    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr window, StringBuilder text, int capacity);
}
#endif
