using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Config;
using Kiln.Bootstrap.Hooks;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Runtime.Mono;
using Kiln.Hosting;
using Kiln.Logging;

namespace Kiln.Bootstrap.Exports;

/// <summary>
/// The functions the managed core calls, exported under the names in <see cref="Bridge"/>.
/// None of them lets an exception escape: there is no managed caller on the other side of the
/// boundary to catch it.
/// </summary>
internal static unsafe class BridgeExports
{
    [UnmanagedCallersOnly(EntryPoint = Bridge.HookAttach, CallConvs = [typeof(CallConvCdecl)])]
    public static void HookAttach(nint* target, nint detour)
    {
        try
        {
            InlineHook.Attach(target, detour);
        }
        catch (Exception problem)
        {
            Log.Error($"Installing a hook failed: {problem}");
        }
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.HookDetach, CallConvs = [typeof(CallConvCdecl)])]
    public static void HookDetach(nint* target, nint detour)
    {
        try
        {
            InlineHook.Detach(target);
        }
        catch (Exception problem)
        {
            Log.Error($"Removing a hook failed: {problem}");
        }
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.LogWrite, CallConvs = [typeof(CallConvCdecl)])]
    public static void LogWrite(int severity, uint textColour, char* text, int textLength, uint tagColour, char* tag, int tagLength)
    {
        try
        {
            if (text == null)
            {
                LogWriter.WriteBlankLine();
                return;
            }

            LogWriter.Write(
                severity switch
                {
                    (int)LogSeverity.Warning => LogSeverity.Warning,
                    (int)LogSeverity.Error => LogSeverity.Error,
                    _ => LogSeverity.Info,
                },
                new Argb(textColour),
                new ReadOnlySpan<char>(text, Math.Max(textLength, 0)),
                hasTag: tag != null,
                new Argb(tagColour),
                tag == null ? default : new ReadOnlySpan<char>(tag, Math.Max(tagLength, 0)));
        }
        catch
        {
            // The log is the only place a failure to log could be reported.
        }
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.ConfigRead, CallConvs = [typeof(CallConvCdecl)])]
    public static int ConfigRead(nint buffer, int capacity)
    {
        string handoff = ConfigStore.Handoff;

        if (buffer != 0 && capacity >= handoff.Length)
        {
            handoff.CopyTo(new Span<char>((void*)buffer, handoff.Length));

            // Not part of the count, but a courtesy to callers that expect a terminated string.
            if (capacity > handoff.Length)
                ((char*)buffer)[handoff.Length] = '\0';
        }

        return handoff.Length;
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.ConsoleOwned, CallConvs = [typeof(CallConvCdecl)])]
    public static byte ConsoleOwned()
    {
#if WINDOWS
        return WindowsConsole.OwnsWindow ? (byte)1 : (byte)0;
#else
        return 0;
#endif
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.MonoInstallHooks, CallConvs = [typeof(CallConvCdecl)])]
    public static void MonoInstallHooks()
    {
        try
        {
            MonoHost.InstallAssemblyResolver();
        }
        catch (Exception problem)
        {
            Log.Error($"Installing the Mono assembly resolver failed: {problem}");
        }
    }

    [UnmanagedCallersOnly(EntryPoint = Bridge.MonoDomain, CallConvs = [typeof(CallConvCdecl)])]
    public static nint MonoDomain() => MonoHost.Domain;

    [UnmanagedCallersOnly(EntryPoint = Bridge.MonoRuntime, CallConvs = [typeof(CallConvCdecl)])]
    public static nint MonoRuntime() => MonoHost.Module;
}
