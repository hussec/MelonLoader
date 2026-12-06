#if WINDOWS
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Proxy;

/// <summary>
/// Makes the bootstrap a faithful stand-in for the system DLL whose name it carries. Each
/// exported stub is overwritten with a jump to the function of the same name in the real DLL,
/// so callers never notice the detour.
/// </summary>
internal static unsafe class ProxyForwarder
{
    /// <summary>A copy of the real DLL kept next to the game takes precedence over the system's.</summary>
    private const string LocalCopySuffix = "_original";

    public static void Activate(nint self)
    {
        string? ownPath = ModulePath(self);
        if (ownPath == null)
            return;

        // Loaded under some other name (injected directly, say): nobody expects forwarded exports.
        string library = Path.GetFileNameWithoutExtension(ownPath);
        if (!ProxyStubs.Libraries.Contains(library, StringComparer.OrdinalIgnoreCase))
            return;

        nint real = LoadReal(Path.GetDirectoryName(ownPath), library);
        if (real == 0)
            return;

        // The names are stored back to back, each ending in a NUL, so they can be handed to
        // GetProcAddress as they are. Only the ones this particular DLL has resolve.
        fixed (byte* names = ProxyStubs.ExportNames)
        {
            byte* end = names + ProxyStubs.ExportNames.Length;
            for (byte* name = names; name < end; name += NativeText.SpanOf(name).Length + 1)
            {
                nint target = Win32.GetProcAddress(real, name);
                nint stub = target == 0 ? 0 : Win32.GetProcAddress(self, name);
                if (stub != 0)
                    WriteJump(stub, target);
            }
        }
    }

    private static string? ModulePath(nint module)
    {
        const int Capacity = 1024;
        char* buffer = stackalloc char[Capacity];
        uint length = Win32.GetModuleFileName(module, buffer, Capacity);
        return length is 0 or >= Capacity ? null : new string(buffer, 0, (int)length);
    }

    private static nint LoadReal(string? ownFolder, string library)
    {
        if (!string.IsNullOrEmpty(ownFolder))
        {
            string local = Path.Combine(ownFolder, library + LocalCopySuffix + ".dll");
            if (File.Exists(local) && NativeLibrary.TryLoad(local, out nint localCopy))
                return localCopy;
        }

        // A full path, so the loader does not simply hand back this very module.
        string system = Path.Combine(Environment.SystemDirectory, library + ".dll");
        return File.Exists(system) && NativeLibrary.TryLoad(system, out nint systemCopy) ? systemCopy : 0;
    }

    private static void WriteJump(nint stub, nint target)
    {
#if X64
        // mov r11, target ; jmp r11
        ReadOnlySpan<byte> code = [0x49, 0xBB, 0, 0, 0, 0, 0, 0, 0, 0, 0x41, 0xFF, 0xE3];
        const int AddressOffset = 2;
#elif X86
        // mov eax, target ; jmp eax
        ReadOnlySpan<byte> code = [0xB8, 0, 0, 0, 0, 0xFF, 0xE0];
        const int AddressOffset = 1;
#else
#error The proxy jump stub is only written for x86 and x64.
#endif

        uint previous;
        if (Win32.VirtualProtect(stub, (nuint)code.Length, Win32.PageExecuteReadWrite, &previous) == 0)
            return;

        code.CopyTo(new Span<byte>((void*)stub, code.Length));
        *(nint*)(stub + AddressOffset) = target;

        Win32.VirtualProtect(stub, (nuint)code.Length, previous, &previous);
        Win32.FlushInstructionCache(Win32.GetCurrentProcess(), stub, (nuint)code.Length);
    }
}
#endif
