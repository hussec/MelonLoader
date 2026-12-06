#if LINUX
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Config;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Entry;

/// <summary>
/// Linux entry point. A preloaded library may define a symbol the program would otherwise take
/// from the C library, and every program calls <c>__libc_start_main</c> exactly once, with its
/// <c>main</c> as an argument. Exporting that function therefore gives Kiln the chance to wrap
/// the game's <c>main</c>, and so to run after all static initialisation and before the engine.
/// </summary>
internal static unsafe class LinuxEntry
{
    private static delegate* unmanaged[Cdecl]<int, byte**, byte**, int> s_gameMain;

    [UnmanagedCallersOnly(EntryPoint = "__libc_start_main", CallConvs = [typeof(CallConvCdecl)])]
    public static int LibcStartMain(
        delegate* unmanaged[Cdecl]<int, byte**, byte**, int> main,
        int argumentCount,
        byte** arguments,
        nint init,
        nint fini,
        nint dynamicLinkerFini,
        nint stackEnd)
    {
        // RTLD_NEXT skips this library, so this is the C library's implementation.
        var startMain = (delegate* unmanaged[Cdecl]<delegate* unmanaged[Cdecl]<int, byte**, byte**, int>, int, byte**, nint, nint, nint, nint, int>)
            Libc.DlSym(Libc.RtldNext, "__libc_start_main");
        if (startMain == null)
            Environment.FailFast("Kiln.Bootstrap: the C library's __libc_start_main could not be found.");

        try
        {
            if (s_gameMain == null && IsUnityPlayer())
            {
                LaunchArguments.Capture(argumentCount, arguments);
                s_gameMain = main;
                main = &GameMain;
            }
        }
        catch
        {
            // Whatever went wrong, the program itself must still start.
        }

        return startMain(main, argumentCount, arguments, init, fini, dynamicLinkerFini, stackEnd);
    }

    /// <summary>
    /// The preload variable is inherited by everything the user's launch command starts, so this
    /// code also runs in shells and launchers on the way to the game. Only the game is of interest.
    /// </summary>
    private static bool IsUnityPlayer()
    {
        nint ownAddress = (nint)(delegate* unmanaged[Cdecl]<int, byte**, byte**, int>)&GameMain;
        if (!SelfModule.TryLocate(ownAddress, out nint handle, out string path) || !GameInfo.Identify(handle))
            return false;

        PreloadEnvironment.RemoveSelf(path);
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GameMain(int argumentCount, byte** arguments, byte** environment)
    {
        Startup.Run();
        return s_gameMain(argumentCount, arguments, environment);
    }
}
#endif
