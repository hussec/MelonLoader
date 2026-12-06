#if WINDOWS
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Config;
using Kiln.Bootstrap.Proxy;

namespace Kiln.Bootstrap.Entry;

/// <summary>
/// Windows entry point. The statically linked DllMain (NativeDllMain) queues a call to the
/// function exported as <c>DllProcessAttach</c>, which runs on the main thread once the loader
/// lock has been released and before the game's own entry point.
/// </summary>
internal static class WindowsEntry
{
    [UnmanagedCallersOnly(EntryPoint = "DllProcessAttach")]
    public static int OnProcessAttach(nint module)
    {
        try
        {
            // First and unconditionally: whoever loaded this DLL expects the system one's
            // functions, whether or not the process turns out to be a game.
            ProxyForwarder.Activate(module);

            if (GameInfo.Identify(module))
            {
                LaunchArguments.Capture();
                Startup.Run();
            }
        }
        catch
        {
            // Whatever went wrong, the program itself must still start.
        }

        return 1;
    }
}
#endif
