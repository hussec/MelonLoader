#if OSX
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Kiln.Bootstrap.Native;

/// <summary>Functions implemented in Entry/MacOS/kilnentry.cpp, which is linked into this library.</summary>
internal static unsafe partial class MacShim
{
    private const string Library = "kilnentry";

    /// <summary>Hands the shim the callback it consults for every mono_/il2cpp_ symbol lookup.</summary>
    [LibraryImport(Library, EntryPoint = "kiln_macos_register_dlsym")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial void RegisterDlsymCallback(delegate* unmanaged[Cdecl]<nint, byte*, nint, nint> callback);

    /// <summary>
    /// dlsym as the system implements it. dyld also applies interposing to addresses obtained
    /// by looking dlsym up at run time, so a lazily bound P/Invoke would land in our own hook.
    /// </summary>
    [LibraryImport(Library, EntryPoint = "kiln_macos_real_dlsym")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint RealDlSym(nint handle, byte* symbol);
}
#endif
