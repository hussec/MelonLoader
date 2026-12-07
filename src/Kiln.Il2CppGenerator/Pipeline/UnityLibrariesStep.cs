using System.IO;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// Obtains the stripped Unity base libraries for the game's engine version. An Il2Cpp build throws
/// away every engine method the game does not call; Il2CppInterop compares the game against the
/// complete libraries to restore ("unstrip") what mods commonly need.
/// </summary>
internal sealed class UnityLibrariesStep : IGeneratorStep
{
    public string Name => "Unity libraries";

    public void Run(GeneratorContext context)
    {
        var log = context.Log;
        var engine = context.Game.EngineVersion;
        if (engine == null)
        {
            throw new GeneratorFailure(
                "The game's Unity version could not be detected, so the matching Unity libraries cannot be chosen.",
                "Set unity.version_override in UserData/" + KilnConfig.FileName + " to the version the game was built with, for example \"2021.3.16f1\".");
        }

        var folder = context.Layout.UnityLibrariesDirectory(engine);
        if (!HasLibraries(folder))
        {
            var archive = context.Layout.UnityLibrariesArchive(engine);
            context.Supply.Ensure(new RemoteFile("the Unity " + engine + " base libraries", context.Sources.UnityLibraries(engine), archive));

            var count = Archive.UnpackLibraries(archive, folder);
            if (count == 0)
            {
                Folders.TryRemove(folder);
                throw new GeneratorFailure(
                    archive + " contains no .dll files, so it cannot be the Unity base libraries.",
                    "Replace it with an archive of the UnityEngine libraries for Unity " + engine + ", or delete it so it is fetched again.");
            }

            // Only now is the archive surplus; until the libraries are safely unpacked it is the cache.
            File.Delete(archive);
            log.Info("Unpacked " + Describe.Count(count, "Unity library", "Unity libraries") + " for Unity " + engine + ".");
        }
        else
        {
            log.Debug("Using the cached Unity " + engine + " libraries in " + folder);
        }

        context.UnityLibrariesDirectory = folder;
    }

    private static bool HasLibraries(string folder)
        => Directory.Exists(folder) && Directory.GetFiles(folder, "*.dll").Length > 0;
}
