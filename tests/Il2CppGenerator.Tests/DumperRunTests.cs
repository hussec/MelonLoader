using System;
using System.IO;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>
/// The Cpp2IL step with a shell script standing in for Cpp2IL. This checks how the tool is launched
/// (arguments, working directory, environment, permissions) and how its results are judged; it says
/// nothing about the real Cpp2IL.
/// </summary>
internal static class DumperRunTests
{
    internal static void Run()
    {
        Check.Section("Running the dumper (stand-in script)");

        if (OperatingSystem.IsWindows())
        {
            Console.WriteLine("  skipped: the stand-in is a shell script");
            return;
        }

        var fixture = new Fixture("dumper");
        var offline = new GeneratorSettings { Offline = true, CallAnalyser = true };
        var home = fixture.Layout.DumperDirectory(DumperRelease.DefaultVersion);
        var executable = Path.Combine(home, "Cpp2IL");
        Directory.CreateDirectory(Path.Combine(home, "Plugins"));
        File.WriteAllText(Path.Combine(home, "Plugins", DumperRelease.RegistrationPlugin), "stand-in plugin");

        // A dump left behind by an earlier, interrupted run.
        Directory.CreateDirectory(Path.Combine(home, "cpp2il_out"));
        File.WriteAllText(Path.Combine(home, "cpp2il_out", "Stale.dll"), "old");

        WriteScript(executable,
            "printf '%s\\n' \"$@\" > args.txt",
            "pwd > cwd.txt",
            "echo \"$NO_COLOR|$DOTNET_BUNDLE_EXTRACT_BASE_DIR\" > env.txt",
            "mkdir -p \"$DOTNET_BUNDLE_EXTRACT_BASE_DIR\" cpp2il_out",
            "echo dummy > cpp2il_out/Assembly-CSharp.dll",
            "echo dummy > cpp2il_out/mscorlib.dll",
            "echo '[Info] pretending to dump the game'",
            "echo 'something worth a warning' >&2",
            "exit 0");

        var context = fixture.Context(offline);
        new Cpp2IlStep().Run(context);

        Check.Equal(Path.Combine(home, "cpp2il_out"), context.DumpDirectory, "the dump folder is handed to the next step");
        Check.Equal(
            "--game-path|" + fixture.Game.GameDirectory + "|--exe-name|Game|--output-as|dummydll|--use-processor|attributeanalyzer|attributeinjector|callanalyzer",
            string.Join("|", File.ReadAllLines(Path.Combine(home, "args.txt"))),
            "each argument reaches the tool intact, including a path with a space in it");
        Check.Equal(home, File.ReadAllText(Path.Combine(home, "cwd.txt")).Trim(), "the tool runs from its own folder");
        Check.Equal("1|" + Path.Combine(home, "SelfExtract"), File.ReadAllText(Path.Combine(home, "env.txt")).Trim(), "colour is turned off and self-extraction is kept inside the tool folder");
        Check.That(!Directory.Exists(Path.Combine(home, "SelfExtract")), "the self-extraction folder is removed afterwards");
        Check.That(!File.Exists(Path.Combine(home, "cpp2il_out", "Stale.dll")), "a dump from an earlier run is cleared first");

        var log = string.Join("\n", fixture.LogLines);
        Check.Contains(log, "[Info] pretending to dump the game", "the tool's output is carried into the log");
        Check.Contains(log, "something worth a warning", "...including what it writes to its error stream");
        Check.Contains(log, "Cpp2IL produced 2 assemblies in ", "the step reports what was produced and how long it took");

        WriteScript(executable, "echo 'unsupported metadata version' >&2", "exit 3");
        var crashed = Check.Fails(() => new Cpp2IlStep().Run(fixture.Context(offline)), "a non-zero exit code fails the step");
        Check.Contains(crashed.Message, "exit code 3", "...the message gives the exit code");
        Check.Contains(crashed.Advice, "il2cpp.dumper_version", "...and the advice names the setting to try");

        WriteScript(executable, "exit 0");
        var silent = Check.Fails(() => new Cpp2IlStep().Run(fixture.Context(offline)), "success without any output is not accepted");
        Check.Contains(silent.Message, "left no assemblies", "...and the message says so");

        File.Delete(executable);
        File.WriteAllText(executable, "#!/no/such/interpreter\n");
        Check.Fails(() => new Cpp2IlStep().Run(fixture.Context(offline)), "a tool that cannot be started is reported, not thrown as a crash");
    }

    /// <summary>Written without the execute bit on purpose: granting it is the runner's job.</summary>
    private static void WriteScript(string path, params string[] lines)
    {
        if (File.Exists(path))
            File.Delete(path);
        File.WriteAllText(path, "#!/bin/sh\n" + string.Join("\n", lines) + "\n");
    }
}
