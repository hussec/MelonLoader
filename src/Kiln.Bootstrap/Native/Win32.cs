#if WINDOWS
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Kiln.Bootstrap.Native;

/// <summary>The Win32 functions the bootstrap calls directly.</summary>
internal static unsafe partial class Win32
{
    private const string Kernel32 = "kernel32.dll";
    private const string User32 = "user32.dll";

    public const uint StdOutputHandle = unchecked((uint)-11);
    public const uint StdErrorHandle = unchecked((uint)-12);
    public static readonly nint InvalidHandle = -1;

    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint FileShareRead = 0x1;
    public const uint FileShareWrite = 0x2;
    public const uint OpenExisting = 3;

    public const uint EnableProcessedOutput = 0x1;
    public const uint EnableVirtualTerminalProcessing = 0x4;
    public const uint CodePageUtf8 = 65001;

    public const uint PageExecuteReadWrite = 0x40;

    public static readonly nint HwndTopMost = -1;
    public const uint SwpNoSize = 0x1;
    public const uint SwpNoMove = 0x2;

    public const uint MbYesNo = 0x4;
    public const uint MbIconQuestion = 0x20;
    public const uint MbSetForeground = 0x10000;
    public const uint MbTopMost = 0x40000;
    public const int IdYes = 6;

    [StructLayout(LayoutKind.Sequential)]
    public struct ConsoleScreenBufferInfo
    {
        public short SizeX, SizeY;
        public short CursorX, CursorY;
        public ushort Attributes;
        public short WindowLeft, WindowTop, WindowRight, WindowBottom;
        public short MaximumX, MaximumY;
    }

    // ---- modules --------------------------------------------------------------------------

    [LibraryImport(Kernel32, EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetModuleHandle(string? name);

    [LibraryImport(Kernel32, EntryPoint = "LoadLibraryW", StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint LoadLibrary(string path);

    [LibraryImport(Kernel32, EntryPoint = "GetModuleFileNameW")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial uint GetModuleFileName(nint module, char* buffer, uint capacity);

    [LibraryImport(Kernel32, EntryPoint = "GetProcAddress")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetProcAddress(nint module, byte* name);

    [LibraryImport(Kernel32, EntryPoint = "GetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetProcAddress(nint module, string name);

    // ---- memory ---------------------------------------------------------------------------

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int VirtualProtect(nint address, nuint size, uint protection, uint* previous);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int FlushInstructionCache(nint process, nint address, nuint size);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetCurrentProcess();

    // ---- handles and files ----------------------------------------------------------------

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetStdHandle(uint which);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int SetStdHandle(uint which, nint handle);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int CloseHandle(nint handle);

    [LibraryImport(Kernel32, EntryPoint = "CreateFileW")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint CreateFile(char* path, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int WriteFile(nint file, byte* buffer, uint count, uint* written, nint overlapped);

    // ---- console --------------------------------------------------------------------------

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int AllocConsole();

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial nint GetConsoleWindow();

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int GetConsoleMode(nint console, uint* mode);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int SetConsoleMode(nint console, uint mode);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int SetConsoleOutputCP(uint codePage);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int GetConsoleScreenBufferInfo(nint console, ConsoleScreenBufferInfo* info);

    [LibraryImport(Kernel32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int SetConsoleTextAttribute(nint console, ushort attributes);

    [LibraryImport(Kernel32, EntryPoint = "WriteConsoleW")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int WriteConsole(nint console, char* text, uint length, uint* written, nint reserved);

    // ---- windows --------------------------------------------------------------------------

    [LibraryImport(User32)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport(User32, EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
    public static partial int MessageBox(nint owner, string text, string caption, uint type);

    /// <summary>Wine's ntdll carries an export that no Windows build has.</summary>
    public static bool IsWine { get; } = DetectWine();

    private static bool DetectWine()
    {
        nint ntdll = GetModuleHandle("ntdll.dll");
        return ntdll != 0 && GetProcAddress(ntdll, "wine_get_version") != 0;
    }
}
#endif
