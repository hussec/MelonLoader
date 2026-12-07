using System.Collections.Generic;
using System.IO;
using Kiln.Il2CppGenerator.Caching;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>The input fingerprint, the state file, and the decision whether to regenerate.</summary>
internal static class CacheTests
{
    internal static void Run()
    {
        Check.Section("Input fingerprint");

        var fixture = new Fixture("cache");
        var settings = new GeneratorSettings();
        var dumper = DumperRelease.Resolve("", HostOs.Linux, "x64");
        InputFingerprint Capture(GeneratorSettings with = null, DumperRelease tool = null, string interop = Fixture.InteropVersion, GameInputs game = null)
            => InputFingerprint.Capture(game ?? fixture.Game, tool ?? dumper, with ?? settings, RenameInputs.Locate(fixture.Layout.Home, (with ?? settings).ObfuscationRegex), interop);

        var baseline = Capture();
        var record = baseline.ToRecord();
        Check.Equal(0, Capture().DifferencesFrom(record).Count, "capturing the same inputs twice gives the same fingerprint");
        Check.That(record["game_assembly"].StartsWith("sha256:") && record["game_assembly"].Length == 7 + 64, "the game library is recorded as a SHA-256 digest");
        Check.Equal("absent", record["rename_map"], "no rename map is recorded as absent");
        Check.Equal(baseline.DifferencesFrom(null).Count, record.Count, "with no record at all, every input counts as changed");

        File.WriteAllText(fixture.Game.GameAssembly, "native code, version 2");
        Check.Equal("the game's code (GameAssembly)", string.Join("; ", Capture().DifferencesFrom(record)), "a game update is noticed and named");
        File.WriteAllText(fixture.Game.GameAssembly, "native code, version 1");

        File.WriteAllText(fixture.Game.Metadata, "metadata, version 2");
        Check.Equal("the game's metadata (global-metadata.dat)", string.Join("; ", Capture().DifferencesFrom(record)), "a metadata change is noticed and named");
        File.WriteAllText(fixture.Game.Metadata, "metadata, version 1");
        Check.Equal(0, Capture().DifferencesFrom(record).Count, "putting the files back restores the fingerprint");

        Check.Equal("the Cpp2IL version", string.Join("; ", Capture(tool: DumperRelease.Resolve("2022.1.0-pre-release.20", HostOs.Linux, "x64")).DifferencesFrom(record)), "a different Cpp2IL release is noticed");
        Check.Equal("the Cpp2IL options", string.Join("; ", Capture(new GeneratorSettings { CallAnalyser = true }).DifferencesFrom(record)), "turning on a Cpp2IL processor is noticed");
        Check.Equal("the Il2CppInterop version", string.Join("; ", Capture(interop: "9.9.9").DifferencesFrom(record)), "a different Il2CppInterop is noticed");
        Check.Equal("the obfuscation pattern (il2cpp.obfuscation_regex)", string.Join("; ", Capture(new GeneratorSettings { ObfuscationRegex = "^[A-Z]{11}$" }).DifferencesFrom(record)), "a new obfuscation pattern is noticed");
        Check.Equal("the Unity version", string.Join("; ", Capture(game: new GameInputs { GameDirectory = fixture.Game.GameDirectory, ExecutableName = "Game", GameAssembly = fixture.Game.GameAssembly, Metadata = fixture.Game.Metadata, EngineVersion = "2022.3.1" }).DifferencesFrom(record)), "a different engine version is noticed");
        Check.Equal(0, Capture(new GeneratorSettings { Offline = true, KeepDumperOutput = true, Verbose = true, ForceRegenerate = true }).DifferencesFrom(record).Count, "settings that do not affect the output do not affect the fingerprint");

        var map = Path.Combine(fixture.Layout.Home, RenameInputs.MapFileName);
        File.WriteAllText(map, "ABCDEFGHIJK;Player\n");
        Check.Equal("the rename map", string.Join("; ", Capture().DifferencesFrom(record)), "adding a rename map is noticed");
        var withMap = Capture().ToRecord();
        File.WriteAllText(map, "ABCDEFGHIJK;Enemy\n");
        Check.Equal("the rename map", string.Join("; ", Capture().DifferencesFrom(withMap)), "editing the rename map is noticed");
        File.Delete(map);

        var missingMetadata = new GameInputs { GameDirectory = fixture.Game.GameDirectory, ExecutableName = "Game", GameAssembly = fixture.Game.GameAssembly, Metadata = Path.Combine(fixture.Root, "nowhere.dat"), EngineVersion = Fixture.Engine };
        Check.Equal("absent", Capture(game: missingMetadata).ToRecord()["metadata"], "metadata that is not where it is expected does not stop fingerprinting");

        Check.Section("Generator.state");

        var statePath = fixture.Layout.StateFile;
        Check.Equal(0, GeneratorState.Load(statePath).Inputs.Count, "a missing state file reads as empty");

        var awkward = new GeneratorSettings { ObfuscationRegex = "^[\\u0100-\\uffff]{3,}$|\"quoted\"|back\\\\slash|tab\\t# not a comment" };
        var state = new GeneratorState
        {
            Inputs = Capture(awkward).ToRecord(),
            Outputs = new List<string> { "Assembly-CSharp.dll", "Il2Cppmscorlib.dll", "UnityEngine.CoreModule.dll" },
        };
        state.Save(statePath);
        var loaded = GeneratorState.Load(statePath);
        Check.Equal(state.Inputs.Count, loaded.Inputs.Count, "every input survives a save and load");
        Check.Equal(awkward.ObfuscationRegex, loaded.Inputs["obfuscation_regex"], "a pattern full of quotes, backslashes and hashes survives unchanged");
        Check.Equal(0, Capture(awkward).DifferencesFrom(loaded.Inputs).Count, "the reloaded record still matches the inputs it was made from");
        Check.Equal("Assembly-CSharp.dll|Il2Cppmscorlib.dll|UnityEngine.CoreModule.dll", string.Join("|", loaded.Outputs), "the output list survives a save and load");
        Check.That(!File.Exists(statePath + ".new"), "saving leaves no draft file behind");

        File.WriteAllText(statePath, "inputs = [not toml");
        Check.Equal(0, GeneratorState.Load(statePath).Inputs.Count, "a damaged state file reads as empty rather than failing");

        Check.Section("Regenerate or reuse");

        var current = Capture();
        var output = fixture.Layout.OutputDirectory;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "Assembly-CSharp.dll"), "x");
        File.WriteAllText(Path.Combine(output, "Il2Cppmscorlib.dll"), "x");
        var good = new GeneratorState { Inputs = current.ToRecord(), Outputs = new List<string> { "Assembly-CSharp.dll", "Il2Cppmscorlib.dll" } };

        Check.That(CacheCheck.Decide(false, good, current, output).UpToDate, "matching inputs and all outputs present: reuse");

        var forced = CacheCheck.Decide(true, good, current, output);
        Check.That(!forced.UpToDate, "il2cpp.force_regenerate overrides a good cache");
        Check.Contains(forced.Reason, "il2cpp.force_regenerate", "...and is given as the reason");

        var never = CacheCheck.Decide(false, new GeneratorState(), current, output);
        Check.That(!never.UpToDate, "no record: regenerate");
        Check.Contains(never.Reason, "no record", "...and the reason says so");

        File.WriteAllText(fixture.Game.GameAssembly, "native code, version 3");
        var updated = CacheCheck.Decide(false, good, Capture(new GeneratorSettings { NativeMethodDetector = true }), output);
        Check.That(!updated.UpToDate, "changed inputs: regenerate");
        Check.Equal("the game's code (GameAssembly) and the Cpp2IL options have changed since the last run", updated.Reason, "...and the reason lists what changed");
        File.WriteAllText(fixture.Game.GameAssembly, "native code, version 1");

        File.Delete(Path.Combine(output, "Il2Cppmscorlib.dll"));
        var incomplete = CacheCheck.Decide(false, good, current, output);
        Check.That(!incomplete.UpToDate, "a deleted output: regenerate");
        Check.Contains(incomplete.Reason, "1 assembly is missing from " + output, "...and the reason says what is missing and where");

        var noOutputs = new GeneratorState { Inputs = current.ToRecord() };
        Check.That(!CacheCheck.Decide(false, noOutputs, current, output).UpToDate, "a record that lists no outputs is not trusted");
    }
}
