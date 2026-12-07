using System.IO;
using System.IO.Compression;
using System.Text;
using Il2CppInterop.Generator;
using Kiln.Il2CppGenerator.Pipeline;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>
/// The local rename inputs. The map format is Il2CppInterop's, so each sample is also fed to the real
/// Il2CppInterop reader to confirm that what we document and count is what it actually accepts.
/// </summary>
internal static class RenameMapTests
{
    private const string Sample =
        "# produced by hand\n" +
        "\n" +
        "Game.ABCDEFGHIJK;Player\n" +
        "Game.ABCDEFGHIJK::LMNOPQRSTUV;Health\r\n" +
        "this line has no separator\n" +
        "Game.WXYZABCDEFG;Enemy;extra columns are tolerated\n";

    internal static void Run()
    {
        Check.Section("Rename inputs");

        var fixture = new Fixture("renames");
        var home = fixture.Layout.Home;
        var plain = Path.Combine(home, "RenameMap.csv");
        var compressed = Path.Combine(home, "RenameMap.csv.gz");

        var none = RenameInputs.Locate(home, "");
        Check.That(none.MapFile == null && none.Pattern == "" && none.CompilePattern() == null, "with nothing configured there is no map and no pattern");

        using (var gzip = new GZipStream(File.Create(compressed), CompressionLevel.Optimal))
            gzip.Write(Encoding.UTF8.GetBytes(Sample));
        Check.Equal(compressed, RenameInputs.Locate(home, "").MapFile, "a compressed map is found");

        File.WriteAllText(plain, Sample, new UTF8Encoding(false));
        var both = RenameInputs.Locate(home, "");
        Check.Equal(plain, both.MapFile, "the plain map wins when both are present");
        Check.Equal(compressed, both.IgnoredMapFile, "...and the other is reported as ignored");

        foreach (var file in new[] { plain, compressed })
        {
            var summary = RenameInputs.Inspect(file);
            Check.Equal(3, summary.Renames, Path.GetFileName(file) + ": usable lines are counted");
            Check.Equal(1, summary.UnusableLines, Path.GetFileName(file) + ": a line without a separator is counted as unusable");

            var options = new GeneratorOptions();
            options.ReadRenameMap(file);
            Check.Equal(summary.Renames, options.RenameMap.Count, Path.GetFileName(file) + ": Il2CppInterop reads the same number of renames");
            Check.That(options.RenameMap.TryGetValue("Game.ABCDEFGHIJK", out var renamed) && renamed == "Player", Path.GetFileName(file) + ": Il2CppInterop maps the obfuscated name to the new one");
        }

        File.WriteAllBytes(compressed, Encoding.UTF8.GetBytes("this is not gzip data"));
        File.Delete(plain);
        var damaged = Check.Fails(() => RenameInputs.Inspect(compressed), "a damaged compressed map is reported");
        Check.Contains(damaged.Message, compressed, "...naming the file");
        File.Delete(compressed);

        Check.That(RenameInputs.Locate(home, "^[A-Z]{11}$").CompilePattern().IsMatch("ABCDEFGHIJK"), "a valid obfuscation pattern compiles");
        var badPattern = Check.Fails(() => RenameInputs.Locate(home, "([A-Z]{11}").CompilePattern(), "an invalid obfuscation pattern is reported");
        Check.Contains(badPattern.Message, "il2cpp.obfuscation_regex", "...naming the setting");

        Check.Section("Rename step");

        File.WriteAllText(plain, Sample);
        File.WriteAllText(compressed, "ignored");
        fixture.LogLines.Clear();
        new RenameMapStep().Run(fixture.Context(new GeneratorSettings { ObfuscationRegex = "^[A-Z]{11}$" }));
        var log = string.Join("\n", fixture.LogLines);
        Check.Contains(log, "Using the rename map RenameMap.csv (3 renames).", "the step says which map is used and how big it is");
        Check.Contains(log, "1 line in the rename map will be ignored", "...warns about unusable lines");
        Check.Contains(log, "Only RenameMap.csv is used.", "...and about the second map");
        Check.Contains(log, "^[A-Z]{11}$", "...and mentions the pattern");

        Check.Fails(() => new RenameMapStep().Run(fixture.Context(new GeneratorSettings { ObfuscationRegex = "(" })), "the step stops on an invalid pattern before any slow work");
    }
}
