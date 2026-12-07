using System;
using System.Runtime.InteropServices;

namespace Kiln;

public enum HostOs
{
    Windows,
    Linux,
    MacOS,
}

/// <summary>Which scripting runtime the game itself was built with.</summary>
public enum ScriptingBackend
{
    Mono,
    Il2Cpp,
}

/// <summary>Facts about the machine and runtime we were injected into.</summary>
public static class Platform
{
    // These are deliberately not constants. A constant is copied into every addon compiled against
    // it, and an addon built against the Windows Kiln.dll would then claim to be on Windows everywhere.

    /// <summary>The operating system this build of Kiln targets.</summary>
    public static HostOs Os { get; } =
#if WINDOWS
        HostOs.Windows;
#elif OSX
        HostOs.MacOS;
#else
        HostOs.Linux;
#endif

    /// <summary>
    /// Mono games run Kiln inside the game's own Mono; Il2Cpp games run it in a side-by-side CoreCLR.
    /// The two builds of Kiln.dll are compiled separately, so this is known at compile time.
    /// </summary>
    public static ScriptingBackend Backend { get; } =
#if NET6_0_OR_GREATER
        ScriptingBackend.Il2Cpp;
#else
        ScriptingBackend.Mono;
#endif

    public static bool IsWindows => Os == HostOs.Windows;
    public static bool IsLinux => Os == HostOs.Linux;
    public static bool IsMacOS => Os == HostOs.MacOS;

    public static bool IsIl2Cpp => Backend == ScriptingBackend.Il2Cpp;
    public static bool IsMono => Backend == ScriptingBackend.Mono;

    public static bool Is64Bit => IntPtr.Size == 8;

    /// <summary>
    /// True on Unity's original Mono (the .NET 2.0/3.5 profile), false on MonoBleedingEdge and on CoreCLR.
    /// </summary>
    public static bool IsLegacyMono => IsMono && Environment.Version.Major < 4;

    /// <summary>"x64", "x86" or "arm64".</summary>
    public static string Architecture { get; } =
#if ARM64
        "arm64";
#elif X86
        "x86";
#else
        "x64";
#endif

    private static bool? _wine;

    /// <summary>True when the Windows build is running under Wine or Proton.</summary>
    public static bool IsWine
    {
        get
        {
            _wine ??= DetectWine();
            return _wine.Value;
        }
    }

    /// <summary>Human-readable operating system description for the log header.</summary>
    public static string OsDescription
    {
        get
        {
#if NET6_0_OR_GREATER
            return RuntimeInformation.OSDescription;
#else
            var name = Os == HostOs.MacOS ? "macOS" : Os.ToString();
            var text = name + " " + Environment.OSVersion.Version;
            return IsWine ? text + " (Wine)" : text;
#endif
        }
    }

    private static bool DetectWine()
    {
#if WINDOWS
        // Wine's ntdll carries an export the real one never has.
        try
        {
            var ntdll = GetModuleHandleW("ntdll.dll");
            return ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
        }
        catch
        {
            return false;
        }
#else
        return false;
#endif
    }

#if WINDOWS
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string name);

    [DllImport("kernel32", CharSet = CharSet.Ansi, BestFitMapping = false)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);
#endif
}
