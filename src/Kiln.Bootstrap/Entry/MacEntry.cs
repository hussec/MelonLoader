#if OSX
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Config;

namespace Kiln.Bootstrap.Entry;

/// <summary>
/// macOS entry point. The C++ shim interposes <c>setrlimit</c>, which the Unity player calls
/// early in its <c>main</c>, and calls this function each time that happens.
/// </summary>
internal static unsafe class MacEntry
{
    private static bool s_started;
    private static bool s_busy;

    [UnmanagedCallersOnly(EntryPoint = "kiln_macos_start", CallConvs = [typeof(CallConvCdecl)])]
    public static void Start()
    {
        // setrlimit is called more than once, and not only by the game: the variable that
        // inserted this library is inherited by other programs until it has been cleaned up.
        if (s_started || s_busy)
            return;

        s_busy = true;
        try
        {
            nint ownAddress = (nint)(delegate* unmanaged[Cdecl]<void>)&Start;
            if (!SelfModule.TryLocate(ownAddress, out nint handle, out string path) || !GameInfo.Identify(handle))
                return;

            s_started = true;
            PreloadEnvironment.RemoveSelf(path);
            LaunchArguments.Capture();
            Startup.Run();
        }
        catch
        {
            // Whatever went wrong, the program itself must still start.
        }
        finally
        {
            s_busy = false;
        }
    }
}
#endif
