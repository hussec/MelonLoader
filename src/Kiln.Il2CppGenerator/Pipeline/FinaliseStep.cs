using System.Collections.Generic;
using System.IO;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// Swaps the freshly generated assemblies into the folder mods load them from, and records the run so
/// the next launch can skip all of this.
/// </summary>
internal sealed class FinaliseStep : IGeneratorStep
{
    public string Name => "finalise";

    public void Run(GeneratorContext context)
    {
        var layout = context.Layout;
        var state = context.State;
        var fresh = Directory.GetFiles(layout.StagingDirectory);
        if (fresh.Length == 0)
        {
            throw new GeneratorFailure(
                "Il2CppInterop finished without writing any assemblies.",
                "Start the game with --kiln.debug and look at the generator's detailed output for the reason.");
        }

        // From here until the new record is saved the output folder is in between two states. Dropping
        // the old record first means an interruption can only ever lead to a rebuild, never to a
        // half-replaced set of assemblies being taken for a finished one.
        var previous = new List<string>(state.Outputs);
        state.Inputs.Clear();
        state.Outputs.Clear();
        state.Save(layout.StateFile);

        // Assemblies from the last run that this run did not produce again would otherwise linger and
        // be picked up by mods as if they still described the game.
        foreach (var name in previous)
        {
            var stale = Path.Combine(layout.OutputDirectory, name);
            if (File.Exists(stale))
                File.Delete(stale);
        }

        Directory.CreateDirectory(layout.OutputDirectory);
        var placed = new List<string>(fresh.Length);
        foreach (var file in fresh)
        {
            var name = Path.GetFileName(file);
            File.Move(file, Path.Combine(layout.OutputDirectory, name), true);
            placed.Add(name);
        }

        placed.Sort(System.StringComparer.Ordinal);
        state.Inputs = context.Fingerprint.ToRecord();
        state.Outputs = placed;
        state.Save(layout.StateFile);

        context.Outputs = placed;
        context.Log.Debug("Moved " + Describe.Count(placed.Count, "assembly", "assemblies") + " into " + layout.OutputDirectory);
    }
}
