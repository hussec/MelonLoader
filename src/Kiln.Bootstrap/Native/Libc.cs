#if LINUX || OSX
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Kiln.Bootstrap.Native;

/// <summary>The handful of C library functions the bootstrap needs on Linux and macOS.</summary>
internal static unsafe partial class Libc
{
    private const string Library = "libc";

    public const int StdOut = 1;
    public const int StdErr = 2;

    public const int RtldLazy = 0x1;
#if OSX
    public const int RtldNoLoad = 0x10;
#else
    public const int RtldNoLoad = 0x4;
#endif

    /// <summary>Pseudo-handle: "the next definition after the calling library".</summary>
    public static readonly nint RtldNext = -1;

    [StructLayout(LayoutKind.Sequential)]
    public struct DlInfo
    {
        public byte* FileName;
        public nint ImageBase;
        public byte* SymbolName;
        public nint SymbolAddress;
    }

    [LibraryImport(Library, EntryPoint = "dlopen", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint DlOpen(string path, int flags);

    [LibraryImport(Library, EntryPoint = "dlsym", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint DlSym(nint handle, string symbol);

    [LibraryImport(Library, EntryPoint = "dlsym")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint DlSym(nint handle, byte* symbol);

    [LibraryImport(Library, EntryPoint = "dladdr")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int DlAddr(nint address, DlInfo* info);

    [LibraryImport(Library, EntryPoint = "setenv", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int SetEnv(string name, string value, int overwrite);

    [LibraryImport(Library, EntryPoint = "unsetenv", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int UnsetEnv(string name);

    [LibraryImport(Library, EntryPoint = "isatty")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int IsATty(int fd);

    [LibraryImport(Library, EntryPoint = "dup")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int Dup(int fd);

    [LibraryImport(Library, EntryPoint = "dup2")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int Dup2(int oldFd, int newFd);

    [LibraryImport(Library, EntryPoint = "write")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint Write(int fd, byte* buffer, nuint count);

    [LibraryImport(Library, EntryPoint = "fileno")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int FileNo(nint stream);

    [LibraryImport(Library, EntryPoint = "fclose")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int FClose(nint stream);

    // macOS has no separate 64-bit entry point; plain fopen is already large-file aware there.
#if OSX
    public const string FOpenSymbol = "fopen";
#else
    public const string FOpenSymbol = "fopen64";
#endif

    [LibraryImport(Library, EntryPoint = FOpenSymbol)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial nint FOpen(byte* path, byte* mode);

    [LibraryImport(Library, EntryPoint = "vfprintf")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int VFPrintF(nint stream, byte* format, nint arguments);

    [LibraryImport(Library, EntryPoint = "vsnprintf")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int VSNPrintF(byte* buffer, nuint size, byte* format, nint arguments);

#if LINUX
    /// <summary>
    /// Walks the loaded objects. The callback receives a <c>dl_phdr_info*</c>, whose first two
    /// members are the load address and the object's path.
    /// </summary>
    [LibraryImport(Library, EntryPoint = "dl_iterate_phdr")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int DlIteratePhdr(delegate* unmanaged[Cdecl]<nint*, nuint, nint, int> callback, nint data);
#endif

#if OSX
    private const string LibSystem = "/usr/lib/libSystem.B.dylib";

    [LibraryImport(LibSystem, EntryPoint = "_NSGetArgc")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial int* NSGetArgc();

    [LibraryImport(LibSystem, EntryPoint = "_NSGetArgv")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static partial byte*** NSGetArgv();
#endif
}
#endif
