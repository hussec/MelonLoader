using System.IO;
using AssetRipper.Primitives;
using Kiln.Game;

namespace Kiln.Il2CppGenerator;

/// <summary>The parts of the game the generator reads.</summary>
internal sealed class GameInputs
{
    /// <summary>The folder Cpp2IL is pointed at: the install folder, or the <c>.app</c> bundle on macOS.</summary>
    public string GameDirectory { get; init; }

    /// <summary>Executable name without extension. Cpp2IL uses it to find the data folder.</summary>
    public string ExecutableName { get; init; }

    /// <summary>The compiled game code (GameAssembly).</summary>
    public string GameAssembly { get; init; }

    /// <summary>global-metadata.dat. Some games hide or relocate it, so it may not exist at this path.</summary>
    public string Metadata { get; init; }

    /// <summary>Engine version as "major.minor.build" (for example 2021.3.16), or null when it is unknown.</summary>
    public string EngineVersion { get; init; }

    public static GameInputs FromLoader()
    {
        var library = Paths.GameAssemblyLibrary;
        if (string.IsNullOrEmpty(library) || !File.Exists(library))
        {
            throw new GeneratorFailure(
                "The game's GameAssembly library could not be found, so there is nothing to generate interop assemblies from.",
                "Verify the game's files through its launcher. If this is a Mono game, the Il2Cpp build of " + KilnInfo.Name + " is the wrong one for it.");
        }

        var engine = GameInfo.EngineVersion;
        return new GameInputs
        {
            GameDirectory = Paths.GameDirectory,
            ExecutableName = Paths.GameExecutableName,
            GameAssembly = library,
            Metadata = Paths.Join(Paths.Il2CppDataDirectory, "Metadata", "global-metadata.dat"),
            EngineVersion = engine == UnityVersion.MinVersion ? null : engine.Major + "." + engine.Minor + "." + engine.Build,
        };
    }
}
