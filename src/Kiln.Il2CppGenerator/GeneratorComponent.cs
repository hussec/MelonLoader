using System;
using System.IO;
using Kiln.Components;
using Kiln.Il2CppGenerator;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;
using Kiln.Logging;

[assembly: KilnComponent(typeof(GeneratorComponent))]

namespace Kiln.Il2CppGenerator;

/// <summary>
/// The component Kiln loads for Il2Cpp games. Mods cannot see an Il2Cpp game's types directly, because
/// the game no longer contains managed code; this produces managed stand-ins for them (interop
/// assemblies) on first launch, and again whenever the game or the tooling changes.
/// </summary>
internal sealed class GeneratorComponent : IInteropGenerator
{
    private static readonly Logger Log = new Logger("Il2CppGenerator");

    public bool Run()
    {
        try
        {
            new Generation(DescribeRunningGame()).Run();
            return true;
        }
        catch (GeneratorFailure failure)
        {
            if (failure.InnerException != null)
                Log.Debug("Underlying error: " + failure.InnerException);

            Log.Error(failure.Message);
            if (failure.Advice != null)
                Log.Error(failure.Advice);
            return false;
        }
        catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
        {
            // A read-only install, a full disk or a file held open by another program: the user's to fix, not a bug.
            Log.Error("The interop assembly generator could not read or write one of its files: " + problem.Message);
            Log.Error("Check that " + Paths.HomeDirectory + " is writable, that the disk is not full, and that security software is not blocking it. Then start the game again.");
            return false;
        }
        catch (Exception unexpected)
        {
            Log.Error("The interop assembly generator ran into a problem it did not expect. This is a bug in " + KilnInfo.Name + "; please report it with this log.", unexpected);
            return false;
        }
    }

    /// <summary>Collects, from the loader's global state, everything a run needs to know.</summary>
    private static GeneratorContext DescribeRunningGame()
    {
        // The game comes first: if there is nothing to generate from, nothing else needs to be read or written.
        var game = GameInputs.FromLoader();
        var settings = GeneratorSettings.FromLoader();
        var layout = new GeneratorLayout(Path.Combine(Paths.DependenciesDirectory, GeneratorLayout.FolderName), Paths.InteropAssembliesDirectory);
        var sources = GeneratorConfig.LoadOrCreate(layout.ConfigFile).ToSources(layout.ConfigFile);

        return new GeneratorContext
        {
            Log = Log,
            Settings = settings,
            Layout = layout,
            Game = game,
            Sources = sources,
            Supply = new FileSupply(settings.Offline, () => new HttpFetcher(Log), Log, layout.ConfigFile),
            Dumper = DumperRelease.Resolve(settings.DumperVersion, HostSystem.Os, HostSystem.Architecture),
            Renames = RenameInputs.Locate(layout.Home, settings.ObfuscationRegex),
            InteropVersion = InteropStep.ToolVersion,
        };
    }
}
