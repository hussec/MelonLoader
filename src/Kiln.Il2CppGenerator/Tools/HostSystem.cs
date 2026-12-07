using System;
using System.Runtime.InteropServices;

namespace Kiln.Il2CppGenerator.Tools;

/// <summary>
/// The system this process is really running on, asked at run time. The generator downloads programs
/// built for a particular system, so it goes by what the runtime reports rather than by which build of
/// Kiln it was compiled alongside.
/// </summary>
internal static class HostSystem
{
    public static HostOs Os
        => OperatingSystem.IsWindows() ? HostOs.Windows
            : OperatingSystem.IsMacOS() ? HostOs.MacOS
            : HostOs.Linux;

    /// <summary>"x64", "x86" or "arm64", in the spelling the rest of Kiln uses.</summary>
    public static string Architecture
        => RuntimeInformation.ProcessArchitecture switch
        {
            System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
            System.Runtime.InteropServices.Architecture.X86 => "x86",
            _ => "x64",
        };
}
