#if WINDOWS
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Hooks;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Logging;

internal static unsafe partial class PlayerLogMirror
{
    private static nint s_playerLog;

    public static void Install()
    {
        PlayerImports.Redirect(
            ("CreateFileW", (nint)(delegate* unmanaged[Stdcall]<char*, uint, uint, nint, uint, uint, nint, nint>)&OnCreateFile),
            ("WriteFile", (nint)(delegate* unmanaged[Stdcall]<nint, byte*, uint, uint*, nint, int>)&OnWriteFile));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnCreateFile(char* path, uint access, uint share, nint security, uint disposition, uint flags, nint template)
    {
        nint handle = Win32.CreateFile(path, access, share, security, disposition, flags, template);
        if (s_playerLog != 0 || path == null || handle == 0 || handle == Win32.InvalidHandle)
            return handle;

        try
        {
            ReadOnlySpan<char> name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(path);
            if (IsPlayerLog(name))
            {
                s_playerLog = handle;
                Log.Detail($"The player log is '{name}'.");
            }
        }
        catch
        {
            // Recognising the file is a convenience; opening it has already succeeded.
        }

        return handle;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnWriteFile(nint file, byte* buffer, uint count, uint* written, nint overlapped)
    {
        bool toPlayerLog = file != 0 && file == s_playerLog;
        bool toConsole = !toPlayerLog && StandardStreams.IsStandard(file);
        if ((!toPlayerLog && !toConsole) || buffer == null)
            return Win32.WriteFile(file, buffer, count, written, overlapped);

        try
        {
            Feed(new ReadOnlySpan<byte>(buffer, checked((int)count)));
        }
        catch
        {
            // A line lost from the mirror is better than an exception inside the engine's logger.
        }

        if (!toConsole)
            return Win32.WriteFile(file, buffer, count, written, overlapped);

        // What was bound for the console has now been shown through Kiln's log instead.
        if (written != null)
            *written = count;
        return 1;
    }
}
#endif
