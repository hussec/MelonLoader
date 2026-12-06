using System;
using Kiln.Logging;

namespace Kiln.Modding;

/// <summary>
/// Orders the addon relative to others: lower values load first and hear events first. The default is 0.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class LoadPriorityAttribute : Attribute
{
    public int Priority { get; }

    public LoadPriorityAttribute(int priority) => Priority = priority;
}

/// <summary>
/// Names assemblies the addon cannot work without. It is skipped, with an explanation, when one is missing,
/// and always loads after the ones that are themselves addons.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class DependsOnAttribute : Attribute
{
    public string[] AssemblyNames { get; }

    public DependsOnAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames ?? new string[0];
}

/// <summary>Names assemblies the addon can use when present. They load first; nothing happens when absent.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class OptionalDependencyAttribute : Attribute
{
    public string[] AssemblyNames { get; }

    public OptionalDependencyAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames ?? new string[0];
}

/// <summary>Names assemblies the addon must not run alongside.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ConflictsWithAttribute : Attribute
{
    public string[] AssemblyNames { get; }

    public ConflictsWithAttribute(params string[] assemblyNames) => AssemblyNames = assemblyNames ?? new string[0];
}

/// <summary>
/// Sets the colour of the addon's name (and optionally its author) in the console,
/// as "#RRGGBB" text: <c>[assembly: AddonColour("#C8643C")]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class AddonColourAttribute : Attribute
{
    public string Name { get; }
    public string Author { get; set; }

    public AddonColourAttribute(string name) => Name = name;

    internal Argb? NameColour => Argb.TryParse(Name, out var colour) ? colour : (Argb?)null;
    internal Argb? AuthorColour => Argb.TryParse(Author, out var colour) ? colour : (Argb?)null;
}

/// <summary>
/// Stops Kiln from applying the assembly's Harmony patch classes automatically.
/// Use it when patches must be applied conditionally or at a particular moment.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ManualPatchingAttribute : Attribute
{
}
