using System.Collections.Generic;
using Kiln.Il2CppGenerator.Caching;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>One part of the work. Steps run in order and stop the run by throwing <see cref="GeneratorFailure"/>.</summary>
internal interface IGeneratorStep
{
    /// <summary>Short name for diagnostics.</summary>
    string Name { get; }

    void Run(GeneratorContext context);
}

/// <summary>
/// What a run knows: its fixed inputs, and the results each step leaves for the ones after it.
/// </summary>
internal sealed class GeneratorContext
{
    public Logger Log { get; init; }
    public GeneratorSettings Settings { get; init; }
    public GeneratorLayout Layout { get; init; }
    public GameInputs Game { get; init; }
    public RemoteSources Sources { get; init; }
    public FileSupply Supply { get; init; }
    public DumperRelease Dumper { get; init; }
    public RenameInputs Renames { get; init; }

    /// <summary>Version of the Il2CppInterop generator that will run, for the log and the fingerprint.</summary>
    public string InteropVersion { get; init; }

    // ---- filled in as the run progresses ----------------------------------------------------

    public InputFingerprint Fingerprint { get; set; }

    public GeneratorState State { get; set; }

    /// <summary>Folder of dummy assemblies, set by <see cref="Cpp2IlStep"/>.</summary>
    public string DumpDirectory { get; set; }

    /// <summary>Folder of stripped Unity libraries, set by <see cref="UnityLibrariesStep"/>.</summary>
    public string UnityLibrariesDirectory { get; set; }

    /// <summary>Names of the assemblies now in the output folder, set by <see cref="FinaliseStep"/>.</summary>
    public List<string> Outputs { get; set; } = new List<string>();
}
