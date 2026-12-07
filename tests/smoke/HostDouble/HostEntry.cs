using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Kiln.NativeHost;

/// <summary>
/// Stands in for the managed host on the far side of the bootstrap's CoreCLR hand-over: same
/// type name, same entry point, and just enough behaviour to show up in the log.
/// </summary>
public static unsafe class HostEntry
{
    private static delegate* unmanaged[Cdecl]<int, uint, char*, int, uint, char*, int, void> s_logWrite;

    [UnmanagedCallersOnly]
    public static int Boot(IntPtr bootstrap, IntPtr* startFunction)
    {
        try
        {
            s_logWrite = (delegate* unmanaged[Cdecl]<int, uint, char*, int, uint, char*, int, void>)
                NativeLibrary.GetExport(bootstrap, "kiln_log_write");
            var configRead = (delegate* unmanaged[Cdecl]<char*, int, int>)
                NativeLibrary.GetExport(bootstrap, "kiln_config_read");

            // FAKEHOST_REFUSE makes the double fail the way a broken installation would.
            if (Environment.GetEnvironmentVariable("FAKEHOST_REFUSE") == "1")
            {
                Say("refusing to boot, as asked");
                return 7;
            }

            Say($"booted on .NET {Environment.Version.Major}; the configuration is {configRead(null, 0)} characters long");
            *startFunction = (IntPtr)(delegate* unmanaged<void>)&Start;
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    [UnmanagedCallersOnly]
    private static void Start() => Say("told to start");

    private static void Say(string text)
    {
        const string Tag = "HostDouble";
        fixed (char* textStart = text, tagStart = Tag)
            s_logWrite(0, 0xFFFFFFFF, textStart, text.Length, 0xFF80C0FF, tagStart, Tag.Length);
    }
}
