using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// The two local ways of telling Il2CppInterop how to treat obfuscated names: a pattern that recognises
/// them (<c>il2cpp.obfuscation_regex</c>), and an optional file of explicit renames in the generator's folder.
/// </summary>
/// <remarks>
/// The rename map is the file Il2CppInterop itself reads: UTF-8 text, one rename per line written as
/// <c>ObfuscatedName;NewName</c>, where empty lines and lines starting with <c>#</c> are skipped. It may be
/// gzip-compressed, in which case its name must end in <c>.gz</c>.
/// </remarks>
internal sealed class RenameInputs
{
    public const string MapFileName = "RenameMap.csv";
    public const string CompressedMapFileName = "RenameMap.csv.gz";

    /// <summary>The obfuscation pattern, or empty when none is set.</summary>
    public string Pattern { get; }

    /// <summary>Full path of the rename map in use, or null when the user has not supplied one.</summary>
    public string MapFile { get; }

    /// <summary>A second map that was found but will not be used, or null.</summary>
    public string IgnoredMapFile { get; }

    private RenameInputs(string pattern, string mapFile, string ignoredMapFile)
    {
        Pattern = pattern ?? "";
        MapFile = mapFile;
        IgnoredMapFile = ignoredMapFile;
    }

    /// <summary>Looks in <paramref name="folder"/> for a rename map. The plain file wins when both forms are present, being the one a person would have edited.</summary>
    public static RenameInputs Locate(string folder, string pattern)
    {
        var plain = Path.Combine(folder, MapFileName);
        var compressed = Path.Combine(folder, CompressedMapFileName);
        var havePlain = File.Exists(plain);
        var haveCompressed = File.Exists(compressed);

        if (havePlain)
            return new RenameInputs(pattern, plain, haveCompressed ? compressed : null);
        return new RenameInputs(pattern, haveCompressed ? compressed : null, null);
    }

    /// <summary>The pattern as a regular expression, or null when none is set.</summary>
    public Regex CompilePattern()
    {
        if (Pattern.Length == 0)
            return null;

        try
        {
            return new Regex(Pattern);
        }
        catch (ArgumentException problem)
        {
            throw new GeneratorFailure(
                "il2cpp.obfuscation_regex is not a valid regular expression: " + problem.Message,
                "Correct or clear the setting in UserData/" + KilnConfig.FileName + " (or the --kiln.il2cpp.regex launch option).",
                problem);
        }
    }

    /// <summary>What a rename map contains, counted the way Il2CppInterop will read it.</summary>
    public readonly struct MapSummary
    {
        public readonly int Renames;
        public readonly int UnusableLines;

        public MapSummary(int renames, int unusableLines)
        {
            Renames = renames;
            UnusableLines = unusableLines;
        }
    }

    /// <summary>
    /// Reads a map from start to finish without keeping it. Il2CppInterop silently skips lines it cannot
    /// use, so this is the only chance to tell the user that a map is damaged or in the wrong format.
    /// </summary>
    public static MapSummary Inspect(string mapFile)
    {
        try
        {
            using var file = File.OpenRead(mapFile);
            using var content = mapFile.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
                ? new GZipStream(file, CompressionMode.Decompress)
                : (Stream)file;
            using var reader = new StreamReader(content, Encoding.UTF8);

            var renames = 0;
            var unusable = 0;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#')
                    continue;

                if (line.Split(';').Length >= 2)
                    renames++;
                else
                    unusable++;
            }

            return new MapSummary(renames, unusable);
        }
        catch (Exception problem) when (problem is InvalidDataException || problem is IOException || problem is UnauthorizedAccessException)
        {
            throw new GeneratorFailure(
                "The rename map " + mapFile + " could not be read: " + problem.Message,
                "Replace the file with a good copy, or remove it to generate without a rename map.",
                problem);
        }
    }
}
