#if LINUX || OSX
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Hooks;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Logging;

internal static unsafe partial class PlayerLogMirror
{
    private const int FormatBufferSize = 8 * 1024;

    // How a va_list travels as an argument decides whether it can be read twice. Where it is a
    // record passed by reference, printing through it uses it up, so the mirror formats from a copy.
#if X64
    private const int VaListRecordSize = 24;
#elif ARM64 && LINUX
    private const int VaListRecordSize = 32;
#else
    // A plain pointer passed by value: the callee advances its own copy.
    private const int VaListRecordSize = 0;
#endif

    private static nint s_playerLog;

    public static void Install()
    {
        PlayerImports.Redirect(
            (Libc.FOpenSymbol, (nint)(delegate* unmanaged[Cdecl]<byte*, byte*, nint>)&OnFOpen),
            ("vfprintf", (nint)(delegate* unmanaged[Cdecl]<nint, byte*, nint, int>)&OnVFPrintF),
            ("__vfprintf_chk", (nint)(delegate* unmanaged[Cdecl]<nint, int, byte*, nint, int>)&OnVFPrintFChecked),
            ("dup2", (nint)(delegate* unmanaged[Cdecl]<int, int, int>)&OnDup2));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnFOpen(byte* path, byte* mode)
    {
        nint stream = Libc.FOpen(path, mode);
        if (stream == 0 || s_playerLog != 0 || path == null || mode == null)
            return stream;

        try
        {
            if (NativeText.SpanOf(mode).Contains((byte)'w') && IsPlayerLog(NativeText.FromUtf8(path)))
            {
                s_playerLog = stream;
                Log.Detail($"The player log is '{NativeText.FromUtf8(path)}'.");
            }
        }
        catch
        {
            // Recognising the file is a convenience; opening it has already succeeded.
        }

        return stream;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnDup2(int from, int to)
    {
        // The engine tries to point its standard streams at the player log. Kiln copies that
        // output itself, and the console has to stay a console.
        return to is Libc.StdOut or Libc.StdErr ? to : Libc.Dup2(from, to);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnVFPrintFChecked(nint stream, int flag, byte* format, nint arguments)
        => Print(stream, format, arguments);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnVFPrintF(nint stream, byte* format, nint arguments) => Print(stream, format, arguments);

    private static int Print(nint stream, byte* format, nint arguments)
    {
        if (stream == 0 || format == null)
            return Libc.VFPrintF(stream, format, arguments);

        bool toPlayerLog = stream == s_playerLog;
        bool toConsole = !toPlayerLog && Libc.FileNo(stream) is Libc.StdOut or Libc.StdErr;
        if (!toPlayerLog && !toConsole)
            return Libc.VFPrintF(stream, format, arguments);

        byte* record = stackalloc byte[32];
        nint spare = arguments;
        if (VaListRecordSize != 0)
        {
            Buffer.MemoryCopy((void*)arguments, record, 32, VaListRecordSize);
            spare = (nint)record;
        }

        byte* text = stackalloc byte[FormatBufferSize];
        int length = Libc.VSNPrintF(text, FormatBufferSize, format, spare);
        if (length > 0)
        {
            try
            {
                Feed(new ReadOnlySpan<byte>(text, Math.Min(length, FormatBufferSize - 1)));
            }
            catch
            {
                // A line lost from the mirror is better than an exception inside the engine's logger.
            }
        }

        // What was bound for the console has now been shown through Kiln's log instead.
        return toConsole ? length : Libc.VFPrintF(stream, format, arguments);
    }
}
#endif
