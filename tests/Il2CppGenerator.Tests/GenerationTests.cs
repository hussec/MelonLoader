using System;
using System.IO;
using Kiln.Il2CppGenerator.Caching;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>
/// The run as a whole, with a stand-in for the two external tools: when the steps run, when they are
/// skipped, how results are swapped into place, and what is left behind after a failure.
/// </summary>
internal static class GenerationTests
{
    /// <summary>Plays the part of Cpp2IL and Il2CppInterop: drops files where the real steps would.</summary>
    private sealed class StandInTools : IGeneratorStep
    {
        public int Runs;
        public string[] Produces = { "Assembly-CSharp.dll", "Il2Cppmscorlib.dll" };
        public bool Fail;

        public string Name => "stand-in tools";

        public void Run(GeneratorContext context)
        {
            Runs++;
            var dump = Path.Combine(context.Layout.DumperDirectory(context.Dumper.Version), DumperRelease.OutputFolder);
            Directory.CreateDirectory(dump);
            File.WriteAllText(Path.Combine(dump, "Assembly-CSharp.dll"), "dummy");
            context.DumpDirectory = dump;

            Directory.CreateDirectory(context.Layout.StagingDirectory);
            foreach (var name in Produces)
                File.WriteAllText(Path.Combine(context.Layout.StagingDirectory, name), "generated on run " + Runs);

            if (Fail)
                throw new GeneratorFailure("The stand-in was told to fail.", "Nothing to do.");
        }
    }

    internal static void Run()
    {
        Check.Section("A whole run");

        var fixture = new Fixture("generation");
        var tools = new StandInTools();
        var steps = new IGeneratorStep[] { tools, new FinaliseStep() };
        var output = fixture.Layout.OutputDirectory;
        var dump = Path.Combine(fixture.Layout.DumperDirectory(DumperRelease.DefaultVersion), DumperRelease.OutputFolder);
        void Generate(GeneratorSettings settings = null) => new Generation(fixture.Context(settings), steps).Run();

        Generate();
        Check.Equal(1, tools.Runs, "the first launch generates");
        Check.Equal("generated on run 1", File.ReadAllText(Path.Combine(output, "Assembly-CSharp.dll")), "the assemblies land in the interop folder");
        Check.That(File.Exists(Path.Combine(output, "Il2Cppmscorlib.dll")), "...all of them");
        Check.That(!Directory.Exists(fixture.Layout.StagingDirectory), "the staging folder is removed");
        Check.That(!Directory.Exists(dump), "the dump is removed");
        Check.Contains(string.Join("\n", fixture.LogLines), "have to be generated because there is no record of them having been generated for this game.", "the log explains why generation was needed");
        Check.Contains(string.Join("\n", fixture.LogLines), "Generated 2 interop assemblies in ", "...and reports the result with the time taken");

        fixture.LogLines.Clear();
        Generate();
        Check.Equal(1, tools.Runs, "the second launch reuses them");
        Check.Contains(string.Join("\n", fixture.LogLines), "The interop assemblies are up to date (checked in ", "...and says so, with the time the check took");

        Generate(new GeneratorSettings { Offline = true, KeepDumperOutput = true, Verbose = true });
        Check.Equal(1, tools.Runs, "settings that do not change the output do not trigger a rebuild");

        File.AppendAllText(fixture.Game.GameAssembly, " plus a patch");
        tools.Produces = new[] { "Assembly-CSharp.dll", "NewInThisVersion.dll" };
        File.WriteAllText(Path.Combine(output, "SomethingElse.dll"), "not ours");
        fixture.LogLines.Clear();
        Generate();
        Check.Equal(2, tools.Runs, "a game update regenerates");
        Check.Contains(string.Join("\n", fixture.LogLines), "because the game's code (GameAssembly) has changed since the last run.", "...and the log names the cause");
        Check.Equal("generated on run 2", File.ReadAllText(Path.Combine(output, "Assembly-CSharp.dll")), "existing assemblies are replaced");
        Check.That(File.Exists(Path.Combine(output, "NewInThisVersion.dll")), "new assemblies are added");
        Check.That(!File.Exists(Path.Combine(output, "Il2Cppmscorlib.dll")), "assemblies the new run did not produce are removed");
        Check.That(File.Exists(Path.Combine(output, "SomethingElse.dll")), "files the generator did not put there are left alone");
        Check.Equal("Assembly-CSharp.dll|NewInThisVersion.dll", string.Join("|", GeneratorState.Load(fixture.Layout.StateFile).Outputs), "the record lists exactly the new outputs");

        Generate(new GeneratorSettings { ForceRegenerate = true });
        Check.Equal(3, tools.Runs, "il2cpp.force_regenerate rebuilds even when nothing changed");

        File.Delete(Path.Combine(output, "NewInThisVersion.dll"));
        Generate();
        Check.Equal(4, tools.Runs, "deleting a generated assembly triggers a rebuild");

        Generate(new GeneratorSettings { CallAnalyser = true, KeepDumperOutput = true });
        Check.Equal(5, tools.Runs, "changing a Cpp2IL option regenerates");
        Check.That(File.Exists(Path.Combine(dump, "Assembly-CSharp.dll")), "il2cpp.keep_dumper_output keeps the dump");
        Directory.Delete(dump, true);

        Check.Section("A failed run");

        tools.Fail = true;
        var before = File.ReadAllText(fixture.Layout.StateFile);
        File.AppendAllText(fixture.Game.GameAssembly, " and another");
        Check.Fails(() => Generate(), "a failing step fails the run");
        Check.Equal(6, tools.Runs, "(the step did run)");
        Check.That(!Directory.Exists(fixture.Layout.StagingDirectory) && !Directory.Exists(dump), "intermediate files are still cleaned up");
        Check.Equal(before, File.ReadAllText(fixture.Layout.StateFile), "the record of the last good run is untouched");
        Check.Equal("generated on run 5", File.ReadAllText(Path.Combine(output, "Assembly-CSharp.dll")), "...and so are its assemblies");

        tools.Fail = false;
        Generate();
        Check.Equal(7, tools.Runs, "the next launch tries again");
        Generate();
        Check.Equal(7, tools.Runs, "...and after it succeeds the cache is good once more");

        Check.Section("An interrupted swap");

        // Simulate the process dying inside FinaliseStep: the record has been dropped, the files are half moved.
        var interrupted = GeneratorState.Load(fixture.Layout.StateFile);
        interrupted.Inputs.Clear();
        interrupted.Outputs.Clear();
        interrupted.Save(fixture.Layout.StateFile);
        Generate();
        Check.Equal(8, tools.Runs, "a run that died while swapping files in is redone, not trusted");

        var nothing = new StandInTools { Produces = Array.Empty<string>() };
        File.AppendAllText(fixture.Game.GameAssembly, " again");
        var empty = Check.Fails(() => new Generation(fixture.Context(), new IGeneratorStep[] { nothing, new FinaliseStep() }).Run(), "a run that produces no assemblies is a failure");
        Check.Contains(empty.Message, "without writing any assemblies", "...and says why");
        Check.That(File.Exists(Path.Combine(output, "Assembly-CSharp.dll")), "...leaving the previous assemblies in place");
    }
}
