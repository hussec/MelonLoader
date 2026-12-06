#nullable disable
using System;
using System.Runtime.InteropServices;

namespace Kiln.Hosting;

/// <summary>Severity understood on both sides of the native boundary.</summary>
public enum LogSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}

/// <summary>
/// The contract between the native bootstrap and the managed core.
/// This file is compiled into both, so the two halves cannot drift apart.
/// </summary>
internal static class Bridge
{
    // ---- symbols the bootstrap exports for the managed core -------------------------------

    public const string HookAttach = "kiln_hook_attach";
    public const string HookDetach = "kiln_hook_detach";
    public const string LogWrite = "kiln_log_write";
    public const string ConfigRead = "kiln_config_read";
    public const string ConsoleOwned = "kiln_console_owned";
    public const string MonoInstallHooks = "kiln_mono_install_hooks";
    public const string MonoDomain = "kiln_mono_domain";
    public const string MonoRuntime = "kiln_mono_runtime";

    // ---- managed entry points the bootstrap looks up ---------------------------------------

    /// <summary>Folder (under the base directory) that holds everything Kiln ships.</summary>
    public const string HomeFolder = "Kiln";
    public const string MonoFolder = "net35";
    public const string CoreClrFolder = "net6";

    public const string CoreAssembly = "Kiln";
    public const string EntryNamespace = "Kiln.Hosting";
    public const string EntryType = "NativeBridge";

    /// <summary>static string Attach(IntPtr bootstrap) - returns null on success, otherwise the failure text.</summary>
    public const string EntryAttach = "Attach";

    /// <summary>static Assembly ResolveAssembly(string name, ushort major, ushort minor, ushort build, ushort revision)</summary>
    public const string EntryResolve = "ResolveAssembly";
    public const int EntryResolveArity = 5;

    /// <summary>Assembly loaded through hostfxr on Il2Cpp games.</summary>
    public const string HostAssembly = "Kiln.NativeHost";
    public const string HostType = "Kiln.NativeHost.HostEntry, Kiln.NativeHost";

    /// <summary>[UnmanagedCallersOnly] static int Boot(IntPtr bootstrap, IntPtr* startFunction) - 0 on success.</summary>
    public const string HostBoot = "Boot";

    /// <summary>Set in the environment once a bootstrap has claimed the process, so child processes stay clean.</summary>
    public const string ClaimedVariable = "KILN_ACTIVE";
}

// Delegate shapes for the exported symbols. Everything is cdecl; text is UTF-16 with an explicit length.

/// <summary>Installs or removes an inline hook. <paramref name="target"/> is updated to the trampoline.</summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal unsafe delegate void HookFn(IntPtr* target, IntPtr detour);

/// <summary>
/// Writes one line to the console and the log file. A null <paramref name="text"/> writes a blank line.
/// A null <paramref name="tag"/> omits the bracketed source tag.
/// </summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
internal delegate void LogWriteFn(
    int severity,
    uint textColour,
    [MarshalAs(UnmanagedType.LPWStr)] string text,
    int textLength,
    uint tagColour,
    [MarshalAs(UnmanagedType.LPWStr)] string tag,
    int tagLength);

/// <summary>
/// Copies the effective configuration (see KilnConfig.ToHandoff) into <paramref name="buffer"/> as UTF-16.
/// Always returns the number of characters required; nothing is copied when the buffer is too small.
/// </summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate int ConfigReadFn(IntPtr buffer, int capacity);

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate byte FlagFn();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate IntPtr PointerFn();

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate void SignalFn();
