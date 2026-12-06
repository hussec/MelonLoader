using System;
#if WINDOWS
using System.Runtime.InteropServices;
#endif

namespace Kiln.Hosting;

internal static class ConsoleTitle
{
    /// <summary>
    /// Names the console window after the loader and game. Only when the bootstrap opened that window
    /// itself: renaming a terminal the user launched the game from would be rude.
    /// </summary>
    internal static void Set(string title)
    {
        if (KilnConfig.Active.Console.KeepTitle || !NativeBridge.ConsoleOwned)
            return;

        if (KilnConfig.Active.Loader.Debug)
            title = "[debug] " + title;

#if WINDOWS
        try
        {
            SetConsoleTitleW(title);
        }
        catch (Exception)
        {
            // Cosmetic.
        }
#endif
    }

#if WINDOWS
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern bool SetConsoleTitleW(string title);
#endif
}
