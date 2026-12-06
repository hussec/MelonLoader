using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Hooks;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Logging;

/// <summary>
/// Keeps the process's standard output and error usable. The engine likes to close them, and on
/// Windows it would also fill the console with its own log if it could see one.
/// </summary>
internal static unsafe class StandardStreams
{
#if WINDOWS
    private static bool s_hidden;

    /// <summary>The standard handles as they were once the console had been set up.</summary>
    public static nint Output { get; private set; }
    public static nint Error { get; private set; }

    public static bool IsStandard(nint handle) => handle != 0 && (handle == Output || handle == Error);

    public static void Remember()
    {
        Output = Win32.GetStdHandle(Win32.StdOutputHandle);
        Error = Win32.GetStdHandle(Win32.StdErrorHandle);
    }

    /// <summary>Stops the player closing the handles from under the runtime and the mods.</summary>
    public static void Protect()
        => PlayerImports.Redirect(("CloseHandle", (nint)(delegate* unmanaged[Stdcall]<nint, int>)&OnCloseHandle));

    /// <summary>
    /// While the engine starts up it attaches its own logging to whatever standard output it
    /// finds. Showing it none keeps the console for Kiln and the mods.
    /// </summary>
    public static void HideFromEngine()
    {
        Win32.SetStdHandle(Win32.StdOutputHandle, 0);
        Win32.SetStdHandle(Win32.StdErrorHandle, 0);
        s_hidden = true;
    }

    public static void RevealToRuntime()
    {
        if (!s_hidden)
            return;

        Win32.SetStdHandle(Win32.StdOutputHandle, Output);
        Win32.SetStdHandle(Win32.StdErrorHandle, Error);
        s_hidden = false;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnCloseHandle(nint handle)
    {
        if (!IsStandard(handle))
            return Win32.CloseHandle(handle);

        if (Log.Verbose)
            Log.Detail("Kept the player from closing a standard handle.");
        return 1;
    }
#else
    public static void HideFromEngine() { }

    public static void RevealToRuntime() { }

#if LINUX
    public static void Protect()
        => PlayerImports.Redirect(("fclose", (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnFClose));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnFClose(nint stream)
    {
        if (stream == 0 || Libc.FileNo(stream) is not (Libc.StdOut or Libc.StdErr))
            return Libc.FClose(stream);

        // Reporting success leaves the descriptor open. Were it closed, the next file the game
        // opened would take its number and receive everything printed afterwards.
        if (Log.Verbose)
            Log.Detail("Kept the player from closing a standard stream.");
        return 0;
    }
#else
    public static void Protect() { }
#endif
#endif
}
