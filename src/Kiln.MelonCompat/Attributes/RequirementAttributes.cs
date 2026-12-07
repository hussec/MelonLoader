using System;
using Semver;

namespace MelonLoader;

// The attributes with which a MelonLoader mod states where it may run. Kiln's loader makes the
// decision; the IsCompatible helpers here exist because mods call them too.

/// <summary>A game the mod supports. Without a developer or name, the mod supports every game.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class MelonGameAttribute : Attribute
{
    private const string Unknown = "UNKNOWN";

    public MelonGameAttribute(string developer = null, string name = null)
    {
        Developer = developer;
        Name = name;
    }

    public string Developer { get; internal set; }
    public string Name { get; internal set; }

    public bool Universal
        => string.IsNullOrEmpty(Developer) || Developer == Unknown || string.IsNullOrEmpty(Name) || Name == Unknown;

    public bool IsCompatible(string developer, string gameName)
        => Universal || (!string.IsNullOrEmpty(developer) && !string.IsNullOrEmpty(gameName) && Developer == developer && Name == gameName);

    public bool IsCompatible(MelonGameAttribute att)
        => IsCompatibleBecauseUniversal(att) || (att.Developer == Developer && att.Name == Name);

    public bool IsCompatibleBecauseUniversal(MelonGameAttribute att)
        => att == null || Universal || att.Universal;
}

/// <summary>A game version the mod supports.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class MelonGameVersionAttribute : Attribute
{
    public MelonGameVersionAttribute(string version = null) => Version = version;

    public string Version { get; internal set; }
    public bool Universal => string.IsNullOrEmpty(Version);
}

/// <summary>A game executable the mod supports, with or without its ".exe".</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class MelonProcessAttribute : Attribute
{
    public MelonProcessAttribute(string exe_name = null) => EXE_Name = WithoutExtension(exe_name);

    public string EXE_Name { get; internal set; }
    public bool Universal => string.IsNullOrEmpty(EXE_Name);

    public bool IsCompatible(string processName)
        => Universal || string.IsNullOrEmpty(processName) || WithoutExtension(processName) == EXE_Name;

    private static string WithoutExtension(string name)
        => name != null && name.EndsWith(".exe") ? name.Substring(0, name.Length - 4) : name;
}

/// <summary>The operating systems the mod supports.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonPlatformAttribute : Attribute
{
    public MelonPlatformAttribute(params CompatiblePlatforms[] platforms) => Platforms = platforms;

    public enum CompatiblePlatforms
    {
        UNIVERSAL,
        WINDOWS_X86,
        WINDOWS_X64,
        ANDROID,
        LINUX,
        MAC,
    }

    public CompatiblePlatforms[] Platforms { get; internal set; }

    public bool IsCompatible(CompatiblePlatforms platform)
        => Platforms == null || Platforms.Length == 0 || Array.IndexOf(Platforms, platform) >= 0;
}

/// <summary>The scripting backend the mod supports.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonPlatformDomainAttribute : Attribute
{
    public MelonPlatformDomainAttribute(CompatibleDomains domain = CompatibleDomains.UNIVERSAL) => Domain = domain;

    public enum CompatibleDomains
    {
        UNIVERSAL,
        MONO,
        IL2CPP,
    }

    public CompatibleDomains Domain { get; internal set; }

    public bool IsCompatible(CompatibleDomains domain)
        => Domain == CompatibleDomains.UNIVERSAL || domain == CompatibleDomains.UNIVERSAL || Domain == domain;
}

/// <summary>
/// The MelonLoader version the mod was written for. Under Kiln it is compared against the MelonLoader
/// API level this layer reproduces (see <see cref="Properties.BuildInfo.Version"/>), not Kiln's version.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class VerifyLoaderVersionAttribute : Attribute
{
    public SemVersion SemVer { get; private set; }
    public bool IsMinimum { get; private set; }

    public int Major => SemVer.Major;
    public int Minor => SemVer.Minor;
    public int Patch => SemVer.Patch;
    public string Prerelease => SemVer.Prerelease;

    public VerifyLoaderVersionAttribute(SemVersion semver, bool is_minimum)
    {
        SemVer = semver;
        IsMinimum = is_minimum;
    }

    public VerifyLoaderVersionAttribute(int major, int minor, int patch) : this(new SemVersion(major, minor, patch), false) { }
    public VerifyLoaderVersionAttribute(int major, int minor, int patch, string prerelease, bool is_minimum = false) : this(new SemVersion(major, minor, patch, prerelease), is_minimum) { }
    public VerifyLoaderVersionAttribute(int major, int minor, int patch, bool is_minimum) : this(new SemVersion(major, minor, patch), is_minimum) { }
    public VerifyLoaderVersionAttribute(string version) : this(version, false) { }
    public VerifyLoaderVersionAttribute(string version, bool is_minimum) : this(SemVersion.Parse(version), is_minimum) { }

    public bool IsCompatible(SemVersion version)
        => SemVer == null || version == null || (IsMinimum ? SemVer <= version : SemVer == version);

    public bool IsCompatible(string version)
        => !SemVersion.TryParse(version, out var parsed) || IsCompatible(parsed);
}

/// <summary>
/// Pins the mod to one exact MelonLoader build by file hash. No Kiln build can ever carry that hash,
/// so a mod that sets one is reported as incompatible; see docs/melonloader-compat.md.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class VerifyLoaderBuildAttribute : Attribute
{
    public string HashCode { get; internal set; }

    public VerifyLoaderBuildAttribute(string hashcode) => HashCode = hashcode;

    public bool IsCompatible(string hashCode)
        => string.IsNullOrEmpty(HashCode) || string.IsNullOrEmpty(hashCode) || HashCode == hashCode;
}

/// <summary>Assemblies the mod may use when present. They only influence load order.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonOptionalDependenciesAttribute : Attribute
{
    public string[] AssemblyNames { get; internal set; }

    public MelonOptionalDependenciesAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames;
}

/// <summary>Assemblies the mod needs beyond those it references directly.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonAdditionalDependenciesAttribute : Attribute
{
    public string[] AssemblyNames { get; internal set; }

    public MelonAdditionalDependenciesAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames;
}

/// <summary>Assemblies the mod cannot run alongside.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonIncompatibleAssembliesAttribute : Attribute
{
    public string[] AssemblyNames { get; internal set; }

    public MelonIncompatibleAssembliesAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames;
}
