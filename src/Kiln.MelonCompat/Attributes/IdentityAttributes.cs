using System;
using MelonLoader.Logging;
using Semver;

namespace MelonLoader;

// The assembly-level attributes a MelonLoader mod describes itself with. They are plain data; the layer
// reads them in MelonFormat and translates them into Kiln's AddonInfo and AddonRequirements.

/// <summary>Names the mod or plugin class in an assembly and gives its name, version and author.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class MelonInfoAttribute : Attribute
{
    public Type SystemType { get; internal set; }
    public string Name { get; internal set; }
    public string Version { get; internal set; }
    public SemVersion SemanticVersion { get; internal set; }
    public string Author { get; internal set; }
    public string DownloadLink { get; internal set; }

    public MelonInfoAttribute(Type type, string name, string version, string author, string downloadLink = null)
    {
        SystemType = type ?? throw new ArgumentNullException(nameof(type));
        Name = name ?? "UNKNOWN";
        Author = author ?? "UNKNOWN";
        DownloadLink = downloadLink;
        Version = string.IsNullOrEmpty(version) ? "1.0.0" : version;

        // Not every mod uses a semantic version; those simply have no SemanticVersion.
        if (SemVersion.TryParse(Version, out var parsed))
            SemanticVersion = parsed;
    }

    public MelonInfoAttribute(Type type, string name, int versionMajor, int versionMinor, int versionRevision, string versionIdentifier, string author, string downloadLink = null)
        : this(type, name, versionMajor + "." + versionMinor + "." + versionRevision + versionIdentifier, author, downloadLink) { }

    public MelonInfoAttribute(Type type, string name, int versionMajor, int versionMinor, int versionRevision, string author, string downloadLink = null)
        : this(type, name, versionMajor, versionMinor, versionRevision, null, author, downloadLink) { }
}

/// <summary>A stable identifier for the mod. Becomes the Kiln addon id, and with it the Harmony id.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonIDAttribute : Attribute
{
    public string ID { get; internal set; }

    public MelonIDAttribute(string id) => ID = id;
    public MelonIDAttribute(int id) => ID = id.ToString();
}

/// <summary>
/// Extra credits for the mod. Kiln has nowhere to show them; the text stays readable through
/// <see cref="MelonBase.AdditionalCredits"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonAdditionalCreditsAttribute : Attribute
{
    public string Credits { get; internal set; }

    public MelonAdditionalCreditsAttribute(string credits) => Credits = credits;
}

/// <summary>The colour of the mod's name in the log.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonColorAttribute : Attribute
{
    [Obsolete("Color is obsolete. Use DrawingColor for full Color support. This will be removed in a future update.", true)]
    public ConsoleColor Color
    {
        get => Kiln.MelonCompat.ConsoleColours.Nearest(DrawingColor);
        set => DrawingColor = Kiln.MelonCompat.ConsoleColours.ToArgb(value);
    }

    public ColorARGB DrawingColor { get; internal set; }

    public MelonColorAttribute() => DrawingColor = MelonLogger.DefaultTextColor;

    [Obsolete("ConsoleColor is obsolete, use the (int, int, int, int) constructor instead. This will be removed in a future update.", true)]
    public MelonColorAttribute(ConsoleColor color)
        => DrawingColor = color == ConsoleColor.Black ? MelonLogger.DefaultMelonColor : Kiln.MelonCompat.ConsoleColours.ToArgb(color);

    public MelonColorAttribute(int alpha, int red, int green, int blue)
        => DrawingColor = ColorARGB.FromArgb((byte)alpha, (byte)red, (byte)green, (byte)blue);
}

/// <summary>The colour of the author's name where the loader lists the mod.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonAuthorColorAttribute : Attribute
{
    [Obsolete("Color is obsolete. Use DrawingColor for full Color support. This will be removed in a future update.", true)]
    public ConsoleColor Color
    {
        get => Kiln.MelonCompat.ConsoleColours.Nearest(DrawingColor);
        set => DrawingColor = Kiln.MelonCompat.ConsoleColours.ToArgb(value);
    }

    public ColorARGB DrawingColor { get; internal set; }

    public MelonAuthorColorAttribute() => DrawingColor = MelonLogger.DefaultTextColor;

    [Obsolete("ConsoleColor is obsolete, use the (int, int, int, int) constructor instead. This will be removed in a future update.", true)]
    public MelonAuthorColorAttribute(ConsoleColor color)
        => DrawingColor = color == ConsoleColor.Black ? MelonLogger.DefaultMelonColor : Kiln.MelonCompat.ConsoleColours.ToArgb(color);

    public MelonAuthorColorAttribute(int alpha, int red, int green, int blue)
        => DrawingColor = ColorARGB.FromArgb((byte)alpha, (byte)red, (byte)green, (byte)blue);
}

/// <summary>Where the mod sits in the load and callback order; lower runs first.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class MelonPriorityAttribute : Attribute
{
    // A public field rather than a property in the MelonLoader API, so it stays one.
    public int Priority;

    public MelonPriorityAttribute(int priority = 0) => Priority = priority;
}

/// <summary>Tells the loader not to apply the assembly's Harmony patch classes automatically.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class HarmonyDontPatchAllAttribute : Attribute
{
    public HarmonyDontPatchAllAttribute() { }
}
