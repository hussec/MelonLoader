using System;
using System.Collections.Generic;
using Kiln.Logging;
using Semver;

namespace Kiln.Modding;

public enum AddonKind
{
    /// <summary>Loaded before the game starts. For work that must happen ahead of the engine.</summary>
    Plugin,

    /// <summary>Loaded once the engine is running. The usual choice.</summary>
    Mod,
}

/// <summary>How an addon describes itself to the user.</summary>
public sealed class AddonInfo
{
    public string Name { get; }
    public string Version { get; }
    public string Author { get; }

    /// <summary>Where to find updates or report problems. Optional.</summary>
    public string Link { get; }

    /// <summary>Stable identifier, used for the Harmony instance. Defaults to the assembly name.</summary>
    public string Id { get; }

    /// <summary><see cref="Version"/> as a semantic version, or null when it does not parse as one.</summary>
    public SemVersion SemanticVersion { get; }

    public AddonInfo(string name, string version, string author, string link = null, string id = null)
    {
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("An addon needs a name.", nameof(name));

        Name = name;
        Version = string.IsNullOrEmpty(version) ? "1.0.0" : version;
        Author = string.IsNullOrEmpty(author) ? null : author;
        Link = string.IsNullOrEmpty(link) ? null : link;
        Id = string.IsNullOrEmpty(id) ? null : id;
        SemanticVersion = SemVersion.TryParse(Version, out var parsed) ? parsed : null;
    }

    public override string ToString()
        => Author == null ? Name + " v" + Version : Name + " v" + Version + " by " + Author;
}

/// <summary>One game an addon supports. A null field matches anything.</summary>
public sealed class GameTarget
{
    public string Developer { get; }
    public string Name { get; }

    public GameTarget(string developer, string name)
    {
        Developer = string.IsNullOrEmpty(developer) ? null : developer;
        Name = string.IsNullOrEmpty(name) ? null : name;
    }

    public bool IsUniversal => Developer == null && Name == null;

    public override string ToString() => IsUniversal ? "any game" : (Developer ?? "*") + " / " + (Name ?? "*");
}

/// <summary>
/// An addon that has been found but not yet created. Formats (Kiln's own, or a compatibility layer's)
/// produce these; the loader decides whether each one may run, and in what order.
/// </summary>
public sealed class AddonCandidate
{
    public AddonKind Kind { get; set; }
    public AddonInfo Info { get; set; }

    /// <summary>The class that will be instantiated. Used for diagnostics.</summary>
    public Type Type { get; set; }

    /// <summary>Builds the addon. Called at most once, after every requirement has passed.</summary>
    public Func<KilnAddon> Create { get; set; }

    /// <summary>Lower values load, and receive events, earlier.</summary>
    public int Priority { get; set; }

    public Argb? Colour { get; set; }
    public Argb? AuthorColour { get; set; }

    /// <summary>Apply every Harmony patch class in the addon's assembly automatically.</summary>
    public bool AutoPatch { get; set; } = true;

    public AddonRequirements Requirements { get; } = new AddonRequirements();
}

/// <summary>Conditions an addon places on its surroundings. Empty lists mean "no restriction".</summary>
public sealed class AddonRequirements
{
    public List<GameTarget> Games { get; } = new List<GameTarget>();

    /// <summary>Executable names, with or without extension.</summary>
    public List<string> Processes { get; } = new List<string>();

    public List<string> GameVersions { get; } = new List<string>();

    public List<HostOs> OperatingSystems { get; } = new List<HostOs>();

    public ScriptingBackend? Backend { get; set; }

    /// <summary>Oldest Kiln release the addon works with.</summary>
    public SemVersion MinimumLoader { get; set; }

    /// <summary>Assembly names that must be present.</summary>
    public List<string> Dependencies { get; } = new List<string>();

    /// <summary>Assembly names that only influence load order.</summary>
    public List<string> OptionalDependencies { get; } = new List<string>();

    /// <summary>Assembly names this addon refuses to run alongside.</summary>
    public List<string> Conflicts { get; } = new List<string>();
}
