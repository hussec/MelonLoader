using System;

namespace Kiln.Modding;

// Everything here narrows where an addon is allowed to run. Without any of them it runs everywhere.

/// <summary>
/// Limits the addon to one game, identified by the developer and product names Unity reports
/// (Kiln prints both at start-up). Repeat for several games.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ForGameAttribute : Attribute
{
    public string Developer { get; }
    public string Name { get; }

    public ForGameAttribute(string developer, string name)
    {
        Developer = developer;
        Name = name;
    }
}

/// <summary>Limits the addon to executables with this name (extension optional). Repeatable.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ForProcessAttribute : Attribute
{
    public string ExecutableName { get; }

    public ForProcessAttribute(string executableName) => ExecutableName = executableName;
}

/// <summary>Limits the addon to specific versions of the game. Repeatable.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ForGameVersionAttribute : Attribute
{
    public string Version { get; }

    public ForGameVersionAttribute(string version) => Version = version;
}

/// <summary>Limits the addon to the listed operating systems.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ForOsAttribute : Attribute
{
    public HostOs[] OperatingSystems { get; }

    public ForOsAttribute(params HostOs[] operatingSystems)
        => OperatingSystems = operatingSystems ?? new HostOs[0];
}

/// <summary>Limits the addon to Mono games or to Il2Cpp games.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ForBackendAttribute : Attribute
{
    public ScriptingBackend Backend { get; }

    public ForBackendAttribute(ScriptingBackend backend) => Backend = backend;
}

/// <summary>States the oldest Kiln release the addon works with, e.g. <c>"0.2.0"</c>.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class RequiresKilnAttribute : Attribute
{
    public string MinimumVersion { get; }

    public RequiresKilnAttribute(string minimumVersion) => MinimumVersion = minimumVersion;
}
