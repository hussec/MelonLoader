using System;
using Semver;

namespace Kiln.MelonCompat;

/// <summary>What this layer claims to be when a mod asks which MelonLoader it is running on.</summary>
internal static class CompatInfo
{
    /// <summary>
    /// The MelonLoader API level reproduced here, taken from this assembly's version so there is
    /// exactly one place (the project file) that states it.
    /// </summary>
    internal static readonly SemVersion ApiVersion = ReadApiVersion();

    internal static readonly string ApiVersionText = ApiVersion.ToString();

    private static SemVersion ReadApiVersion()
    {
        Version version = typeof(CompatInfo).Assembly.GetName().Version;
        return new SemVersion(version.Major, version.Minor, version.Build);
    }
}
