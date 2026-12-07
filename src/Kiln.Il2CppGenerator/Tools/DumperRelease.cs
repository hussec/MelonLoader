using System;
using System.Collections.Generic;
using Semver;

namespace Kiln.Il2CppGenerator.Tools;

/// <summary>How a Cpp2IL release is distributed.</summary>
internal enum DumperPackaging
{
    /// <summary>One self-contained executable.</summary>
    SingleFile,

    /// <summary>A zip of the .NET Framework build (Windows only).</summary>
    FrameworkArchive,
}

/// <summary>
/// Everything that depends on which Cpp2IL release is in use: the file to download for this machine,
/// what the program is called once installed, and the command line it understands. File names, option
/// names and the output folder are Cpp2IL's own and have to be matched exactly.
/// </summary>
internal sealed class DumperRelease
{
    /// <summary>
    /// The release used unless <c>il2cpp.dumper_version</c> names another. At the time of writing it is
    /// the newest release Cpp2IL publishes, it ships a build for every system Kiln runs on (it is the
    /// first with ARM64 builds for Linux and macOS), and its dummy assemblies are what the pinned
    /// Il2CppInterop generator expects as input.
    /// </summary>
    public const string DefaultVersion = "2022.1.0-pre-release.21";

    /// <summary>Folder, relative to the working directory, where Cpp2IL writes the dummy assemblies.</summary>
    public const string OutputFolder = "cpp2il_out";

    /// <summary>Folder beside the executable that Cpp2IL loads plugins from.</summary>
    public const string PluginFolder = "Plugins";

    /// <summary>Lets Cpp2IL read games whose CodeRegistration structure has been stripped from the binary.</summary>
    public const string RegistrationPlugin = "Cpp2IL.Plugin.StrippedCodeRegSupport.dll";

    private const string ToolName = "Cpp2IL";

    // From this release on the self-contained Windows build is the one to use; before it, Windows has to
    // run the .NET Framework build. The stripped-registration plugin is used from the same release.
    private static readonly SemVersion SelfContainedSince = SemVersion.Parse("2022.1.0-pre-release.18");

    // The 2022.1 line replaced the "skip" switches with selectable output formats and processors.
    private static readonly SemVersion ProcessorsSince = SemVersion.Parse("2022.1.0-0");

    private static readonly SemVersion ArmBuildsSince = SemVersion.Parse("2022.1.0-pre-release.21");

    /// <summary>The release name exactly as it appears in download addresses.</summary>
    public string Version { get; }

    public DumperPackaging Packaging { get; }

    /// <summary>Name of the file to download for this machine.</summary>
    public string AssetName { get; }

    /// <summary>What the program is called once installed.</summary>
    public string ExecutableName { get; }

    /// <summary>Whether the stripped-registration plugin belongs beside this release.</summary>
    public bool UsesRegistrationPlugin { get; }

    /// <summary>True for releases that take <c>--output-as</c> and <c>--use-processor</c>.</summary>
    public bool HasProcessors { get; }

    private DumperRelease(string version, DumperPackaging packaging, string assetName, string executableName, bool plugin, bool processors)
    {
        Version = version;
        Packaging = packaging;
        AssetName = assetName;
        ExecutableName = executableName;
        UsesRegistrationPlugin = plugin;
        HasProcessors = processors;
    }

    /// <summary>
    /// Works out what to use on a given system. <paramref name="pinned"/> is the user's choice of
    /// release and may be empty; <paramref name="architecture"/> is "x64", "x86" or "arm64".
    /// </summary>
    public static DumperRelease Resolve(string pinned, HostOs os, string architecture)
    {
        var text = string.IsNullOrWhiteSpace(pinned) ? DefaultVersion : pinned.Trim();

        // The version becomes a folder name and part of a web address. Anything that parses as a
        // semantic version is safe for both: digits, letters, dots, hyphens and a plus sign at most.
        if (!SemVersion.TryParse(text, out var version))
        {
            throw new GeneratorFailure(
                "il2cpp.dumper_version is set to '" + text + "', which is not the name of a Cpp2IL release.",
                "Use a release name such as " + DefaultVersion + ", or clear the setting in UserData/" + KilnConfig.FileName + " to use the default.");
        }

        var modern = version >= SelfContainedSince;
        var arm = architecture == "arm64" && version >= ArmBuildsSince;
        var processors = version >= ProcessorsSince;
        var prefix = ToolName + "-" + text + "-";

        switch (os)
        {
            case HostOs.Windows:
                // There is no ARM64 Windows build; the x64 one runs there under emulation.
                return modern
                    ? new DumperRelease(text, DumperPackaging.SingleFile, prefix + "Windows.exe", ToolName + ".exe", true, processors)
                    : new DumperRelease(text, DumperPackaging.FrameworkArchive, prefix + "Windows-Netframework472.zip", ToolName + ".exe", false, processors);

            case HostOs.MacOS:
                // Without a native build, Apple silicon runs the Intel one through Rosetta.
                return new DumperRelease(text, DumperPackaging.SingleFile, prefix + (arm ? "OSX-ARM64" : "OSX"), ToolName, modern, processors);

            default:
                if (architecture == "arm64" && !arm)
                {
                    throw new GeneratorFailure(
                        "Cpp2IL " + text + " has no build for ARM64 Linux.",
                        "Set il2cpp.dumper_version to " + ArmBuildsSince + " or newer, or clear it to use the default.");
                }

                return new DumperRelease(text, DumperPackaging.SingleFile, prefix + (arm ? "Linux-ARM64" : "Linux"), ToolName, modern, processors);
        }
    }

    /// <summary>The processing layers Cpp2IL is asked to run, in order. Empty for releases without them.</summary>
    public IReadOnlyList<string> Processors(GeneratorSettings settings)
    {
        var processors = new List<string>();
        if (!HasProcessors)
            return processors;

        // These two restore the attributes Il2CppInterop relies on to name and classify members.
        processors.Add("attributeanalyzer");
        processors.Add("attributeinjector");
        if (settings.CallAnalyser)
            processors.Add("callanalyzer");
        if (settings.NativeMethodDetector)
            processors.Add("nativemethoddetector");
        return processors;
    }

    /// <summary>The full command line for dumping <paramref name="game"/> as dummy assemblies.</summary>
    public IReadOnlyList<string> Arguments(GameInputs game, GeneratorSettings settings)
    {
        var arguments = new List<string>();
        if (settings.Verbose)
            arguments.Add("--verbose");

        arguments.Add("--game-path");
        arguments.Add(game.GameDirectory);
        arguments.Add("--exe-name");
        arguments.Add(game.ExecutableName);

        if (HasProcessors)
        {
            arguments.Add("--output-as");
            arguments.Add("dummydll");
            arguments.Add("--use-processor");
            arguments.AddRange(Processors(settings));
        }
        else
        {
            // The 2022.0 line always writes dummy assemblies; these switches turn off everything else
            // it would do, and stop it waiting for an answer nobody is there to type.
            arguments.Add("--skip-analysis");
            arguments.Add("--skip-metadata-txts");
            arguments.Add("--disable-registration-prompts");
        }

        return arguments;
    }
}
