using Semver;

namespace Kiln;

/// <summary>Who we are and which build this is.</summary>
public static class KilnInfo
{
    public const string Name = "Kiln";

    /// <summary>Semantic version of the running loader.</summary>
    public static SemVersion Version { get; }

    public static string VersionText { get; }

    /// <summary>"Kiln v0.1.0" - what goes in the console title and at the top of the log.</summary>
    public static string Banner => Name + " v" + VersionText;

    static KilnInfo()
    {
        // The fourth component of the assembly version is only non-zero on CI builds.
        var assembly = typeof(KilnInfo).Assembly.GetName().Version;
        var prerelease = assembly.Revision > 0 ? "ci." + assembly.Revision : "";
        Version = new SemVersion(assembly.Major, assembly.Minor, assembly.Build, prerelease);
        VersionText = Version.ToString();
    }
}
