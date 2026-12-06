#if LINUX || OSX
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Entry;

/// <summary>Finds this library among the modules of the process it was preloaded into.</summary>
internal static unsafe class SelfModule
{
    /// <summary>
    /// Asks the dynamic linker which file contains <paramref name="ownAddress"/> and opens a
    /// handle to it. The library is already loaded, so this never maps anything new.
    /// </summary>
    public static bool TryLocate(nint ownAddress, out nint handle, out string path)
    {
        handle = 0;
        path = "";

        Libc.DlInfo info;
        if (Libc.DlAddr(ownAddress, &info) == 0 || info.FileName == null)
            return false;

        string? loadedAs = NativeText.FromUtf8(info.FileName);
        if (string.IsNullOrEmpty(loadedAs))
            return false;

        handle = Libc.DlOpen(loadedAs, Libc.RtldLazy | Libc.RtldNoLoad);
        path = Path.GetFullPath(loadedAs);
        return handle != 0;
    }
}
#endif
