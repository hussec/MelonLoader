using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Kiln.Il2CppGenerator.Caching;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// One pass of the generator: decide whether there is anything to do and, if so, run the steps in order.
/// </summary>
internal sealed class Generation
{
    private readonly GeneratorContext _context;
    private readonly IReadOnlyList<IGeneratorStep> _steps;

    public Generation(GeneratorContext context)
        : this(context, new IGeneratorStep[]
        {
            // Cheap checks first, so mistakes in the settings surface before the long-running tools start.
            new RenameMapStep(),
            new UnityLibrariesStep(),
            new Cpp2IlStep(),
            new InteropStep(),
            new FinaliseStep(),
        })
    {
    }

    internal Generation(GeneratorContext context, IReadOnlyList<IGeneratorStep> steps)
    {
        _context = context;
        _steps = steps;
    }

    /// <summary>Returns once current assemblies are in place. Throws <see cref="GeneratorFailure"/> when that cannot be achieved.</summary>
    public void Run()
    {
        var context = _context;
        var log = context.Log;
        var total = Stopwatch.StartNew();

        log.Debug("Game library: " + context.Game.GameAssembly);
        context.State = GeneratorState.Load(context.Layout.StateFile);
        context.Fingerprint = InputFingerprint.Capture(context.Game, context.Dumper, context.Settings, context.Renames, context.InteropVersion);

        var decision = CacheCheck.Decide(context.Settings.ForceRegenerate, context.State, context.Fingerprint, context.Layout.OutputDirectory);
        if (decision.UpToDate)
        {
            context.Outputs = new List<string>(context.State.Outputs);
            log.Info("The interop assemblies are up to date (checked in " + Describe.Duration(total.Elapsed) + ").");
            return;
        }

        log.Info("The interop assemblies have to be generated because " + decision.Reason + ".");
        log.Info("Using Cpp2IL " + context.Dumper.Version + " and Il2CppInterop " + context.InteropVersion
            + " for Unity " + (context.Game.EngineVersion ?? "(unknown version)") + ".");
        if (context.Settings.Offline)
            log.Info("Offline mode is on: only files already in " + context.Layout.Home + " will be used.");
        log.Info("This can take several minutes. Please leave the game running until it has finished.");

        using (new ConsoleCloseGuard())
        {
            try
            {
                foreach (var step in _steps)
                {
                    var watch = Stopwatch.StartNew();
                    step.Run(context);
                    log.Debug("Step '" + step.Name + "' took " + Describe.Duration(watch.Elapsed) + ".");
                }
            }
            finally
            {
                TidyUp();
            }
        }

        log.Info("Generated " + Describe.Count(context.Outputs.Count, "interop assembly", "interop assemblies")
            + " in " + Describe.Duration(total.Elapsed) + ". They are in " + context.Layout.OutputDirectory + ".");
    }

    /// <summary>Removes the intermediate files, whether the run succeeded or not.</summary>
    private void TidyUp()
    {
        var context = _context;
        Remove(context.Layout.StagingDirectory);

        var dump = Path.Combine(context.Layout.DumperDirectory(context.Dumper.Version), DumperRelease.OutputFolder);
        if (!Directory.Exists(dump))
            return;

        if (context.Settings.KeepDumperOutput)
            context.Log.Info("Cpp2IL's output has been kept in " + dump + " (il2cpp.keep_dumper_output).");
        else
            Remove(dump);
    }

    private void Remove(string folder)
    {
        if (!Folders.TryRemove(folder))
            _context.Log.Warn("Could not delete " + folder + ". It is no longer needed and can be removed by hand.");
    }
}
