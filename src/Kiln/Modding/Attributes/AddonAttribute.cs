using System;

namespace Kiln.Modding;

/// <summary>
/// Declares an addon. Put one on the assembly for each mod or plugin class it contains:
/// <code>[assembly: Addon(typeof(MyMod), "My Mod", "1.0.0", "Me")]</code>
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class AddonAttribute : Attribute
{
    /// <summary>A class deriving from <see cref="KilnMod"/> or <see cref="KilnPlugin"/> with a parameterless constructor.</summary>
    public Type Type { get; }

    public string Name { get; }
    public string Version { get; }
    public string Author { get; }

    /// <summary>Optional web address for updates and support.</summary>
    public string Link { get; set; }

    /// <summary>Optional stable identifier. Defaults to the assembly name.</summary>
    public string Id { get; set; }

    public AddonAttribute(Type type, string name, string version, string author = null)
    {
        Type = type;
        Name = name;
        Version = version;
        Author = author;
    }
}
