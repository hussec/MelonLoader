using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// Runs Cpp2IL over the game. Il2Cpp compiles the game's C# to native code but keeps a description of
/// every type in global-metadata.dat; Cpp2IL turns the two back into "dummy" assemblies that have all
/// the types and signatures and no method bodies. Those are the raw material for Il2CppInterop.
/// </summary>
internal sealed class Cpp2IlStep : IGeneratorStep
{
    public string Name => "Cpp2IL";

    public void Run(GeneratorContext context)
    {
        var log = context.Log;
        var release = context.Dumper;
        var home = context.Layout.DumperDirectory(release.Version);
        var executable = Path.Combine(home, release.ExecutableName);

        Install(context, home, executable);

        // A dump left by an interrupted run must not be mixed with this one.
        var dump = Path.Combine(home, DumperRelease.OutputFolder);
        if (Directory.Exists(dump))
            Directory.Delete(dump, true);

        // The single-file build unpacks parts of itself before starting. Keeping that inside our own
        // folder, rather than the user's temp directory, means it can be cleaned up reliably.
        var unpacked = Path.Combine(home, "SelfExtract");
        var environment = new Dictionary<string, string>
        {
            ["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = unpacked,
            // The output goes to a log file, where colour codes are just noise.
            ["NO_COLOR"] = "1",
        };

        log.Info("Dumping the game with Cpp2IL " + release.Version + ". On a large game this is the slow part.");
        var watch = Stopwatch.StartNew();
        int exitCode;
        try
        {
            // Cpp2IL writes to cpp2il_out under its working directory, hence running it from its own folder.
            exitCode = ToolRunner.Run(executable, release.Arguments(context.Game, context.Settings), home, environment, log.Info, log.Warn);
        }
        finally
        {
            Folders.TryRemove(unpacked);
        }

        if (exitCode != 0)
        {
            throw new GeneratorFailure(
                "Cpp2IL stopped with exit code " + exitCode + " before it finished dumping the game. Its own messages are above.",
                "If the game was updated recently it may need a newer Cpp2IL: set il2cpp.dumper_version in UserData/" + KilnConfig.FileName
                + ". Games that encrypt or relocate global-metadata.dat cannot be dumped this way.");
        }

        var produced = Directory.Exists(dump) ? Directory.GetFiles(dump, "*.dll").Length : 0;
        if (produced == 0)
        {
            throw new GeneratorFailure(
                "Cpp2IL reported success but left no assemblies in " + dump + ".",
                "Start the game with --kiln.debug to see Cpp2IL's detailed output, and check that il2cpp.dumper_version names a release that supports this game.");
        }

        context.DumpDirectory = dump;
        log.Info("Cpp2IL produced " + Describe.Count(produced, "assembly", "assemblies") + " in " + Describe.Duration(watch.Elapsed) + ".");
    }

    /// <summary>Makes sure the release, and its plugin where one applies, are in the cache.</summary>
    private static void Install(GeneratorContext context, string home, string executable)
    {
        var release = context.Dumper;
        var label = "Cpp2IL " + release.Version;
        var address = context.Sources.DumperAsset(release.Version, release.AssetName);

        if (release.Packaging == DumperPackaging.SingleFile)
        {
            context.Supply.Ensure(new RemoteFile(label, address, executable));
        }
        else if (!File.Exists(executable))
        {
            var archive = context.Layout.DumperArchive(release.Version);
            context.Supply.Ensure(new RemoteFile(label, address, archive));
            Archive.Unpack(archive, home);
            File.Delete(archive);

            if (!File.Exists(executable))
            {
                throw new GeneratorFailure(
                    "The Cpp2IL archive for " + release.Version + " did not contain " + release.ExecutableName + ".",
                    "Check that il2cpp.dumper_version names a real Cpp2IL release and that " + context.Sources.ConfigFile + " points at the right place.");
            }
        }

        if (release.UsesRegistrationPlugin)
        {
            context.Supply.Ensure(new RemoteFile(
                "the Cpp2IL plugin for stripped registration data",
                context.Sources.DumperAsset(release.Version, DumperRelease.RegistrationPlugin),
                Paths.Join(home, DumperRelease.PluginFolder, DumperRelease.RegistrationPlugin)));
        }
    }
}
