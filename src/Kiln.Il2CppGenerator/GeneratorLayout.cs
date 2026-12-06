using System.IO;

namespace Kiln.Il2CppGenerator;

/// <summary>
/// Where the generator keeps its files. Everything except the finished assemblies lives in one folder,
/// so clearing the cache is a matter of deleting it.
/// </summary>
/// <remarks>
/// <code>
/// Il2CppGenerator/
///   Kiln.Il2CppGenerator.dll
///   Generator.cfg                  download addresses (yours to edit)
///   Generator.state                what the last successful run was built from
///   RenameMap.csv[.gz]             optional, supplied by the user
///   Cpp2IL/&lt;release&gt;/             the dumper, one folder per release
///   UnityLibraries/&lt;engine&gt;/      stripped Unity libraries, one folder per engine version
///   Staging/                       fresh assemblies before they are moved into place
/// </code>
/// </remarks>
internal sealed class GeneratorLayout
{
    public const string FolderName = "Il2CppGenerator";
    public const string ConfigFileName = "Generator.cfg";
    public const string StateFileName = "Generator.state";

    /// <summary>The generator's own folder.</summary>
    public string Home { get; }

    /// <summary>Where finished interop assemblies go; mods reference them from here.</summary>
    public string OutputDirectory { get; }

    public GeneratorLayout(string home, string outputDirectory)
    {
        Home = Path.GetFullPath(home);
        OutputDirectory = Path.GetFullPath(outputDirectory);
    }

    public string ConfigFile => Path.Combine(Home, ConfigFileName);

    public string StateFile => Path.Combine(Home, StateFileName);

    public string StagingDirectory => Path.Combine(Home, "Staging");

    /// <summary>Keeping releases side by side means changing the pinned version never needs a fresh download of the old one.</summary>
    public string DumperDirectory(string release) => Path.Combine(Home, "Cpp2IL", release);

    /// <summary>Only used by releases that are distributed as an archive rather than a single executable.</summary>
    public string DumperArchive(string release) => DumperDirectory(release) + ".zip";

    public string UnityLibrariesDirectory(string engineVersion) => Path.Combine(Home, "UnityLibraries", engineVersion);

    public string UnityLibrariesArchive(string engineVersion) => UnityLibrariesDirectory(engineVersion) + ".zip";
}
