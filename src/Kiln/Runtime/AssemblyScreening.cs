#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AsmResolver.DotNet;
using AsmResolver.PE.DotNet.Metadata;
using AsmResolver.PE.DotNet.Metadata.Tables;
using Kiln.Logging;

namespace Kiln.Runtime;

/// <summary>
/// Refuses assemblies that have been run through an obfuscator. A mod is code a stranger asks the
/// player to run with full access to their machine; the one thing that keeps that tolerable is that
/// anyone can open the file and read what it does. Obfuscation removes exactly that, and in practice
/// its main use in this scene is hiding things nobody would install knowingly.
///
/// The test is a heuristic over the names in the metadata: they must be made of characters a compiler
/// could have produced, and taken together they must look like words rather than noise.
/// </summary>
internal static class AssemblyScreening
{
    // Besides letters and digits, these turn up in compiler-generated names (closures, generics,
    // explicit interface implementations, anonymous types and so on).
    private const string CompilerPunctuation = "_<>`.=-|,[]$:@()?{}!";

    // Too few names say nothing statistically; small assemblies are judged on characters alone.
    private const int SmallestSample = 25;

    // Shannon entropy, in bits per character, of all type and method names together. Names people
    // write land comfortably inside this band. Runs of one repeated symbol fall below it and random
    // strings rise above it.
    private const double LowestEntropy = 4.0;
    private const double HighestEntropy = 5.5;

    [ThreadStatic]
    private static bool _screening;

    /// <summary>Loads and exercises the metadata reader once, so later screening causes no assembly loads of its own.</summary>
    internal static void WarmUp()
    {
        var own = typeof(AssemblyScreening).Assembly.Location;
        if (!string.IsNullOrEmpty(own))
            Examine(ModuleDefinition.FromFile(own));
    }

    /// <summary>Throws <see cref="BadImageFormatException"/> when the file at <paramref name="path"/> fails the screen.</summary>
    internal static void Require(string path)
    {
        if (_screening || IsOwnFile(path))
            return;

        Require(() => ModuleDefinition.FromFile(path), Path.GetFileName(path));
    }

    /// <summary>Throws <see cref="BadImageFormatException"/> when the in-memory assembly fails the screen.</summary>
    internal static void Require(byte[] image, string description)
    {
        if (_screening)
            return;

        Require(() => ModuleDefinition.FromBytes(image), description);
    }

    private static void Require(Func<ModuleDefinition> open, string description)
    {
        string problem;
        _screening = true;
        try
        {
            problem = Examine(open());
        }
        catch (Exception)
        {
            // Not something the reader understands - a native library, most often. The runtime is
            // about to look at it too and will say so in its own words.
            return;
        }
        finally
        {
            _screening = false;
        }

        if (problem == null)
            return;

        var message = "Refusing to load " + description + ": " + problem
            + ". Obfuscated assemblies are not accepted, because nobody can check what they do.";
        Log.Core.Warn(message);
        throw new BadImageFormatException(message);
    }

    /// <summary>
    /// Kiln's own files and the interop assemblies it generated need no screening, and the latter are
    /// by far the largest assemblies in the process.
    /// </summary>
    private static bool IsOwnFile(string path)
    {
        var home = Paths.HomeDirectory;
        if (string.IsNullOrEmpty(home))
            return false;

        try
        {
            var full = Path.GetFullPath(path);
            var prefix = home.EndsWith(Path.DirectorySeparatorChar) ? home : home + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, Platform.IsLinux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Returns what is wrong with the module, or null when nothing is.</summary>
    private static string Examine(ModuleDefinition module)
    {
        if (module.Assembly == null || module.Assembly.Modules.Count != 1)
            return "it is not a single-module assembly";

        var frequencies = new Dictionary<char, int>();
        var names = 0;

        foreach (var type in module.GetAllTypes())
        {
            // A delegate with fields of its own is a known trick for smuggling state past decompilers.
            if (type.BaseType != null && type.BaseType.IsTypeOf("System", "MulticastDelegate") && type.Fields.Count != 0)
                return "the delegate type " + type.Name + " declares fields";

            string space = type.Namespace;
            if (space != null && !IsPlausibleName(space))
                return "a namespace contains characters no compiler emits";

            string name = type.Name;
            if (!IsPlausibleName(name))
                return "a type name contains characters no compiler emits";

            Tally(name, frequencies);
            names++;
        }

        // Read straight from the method table, so methods that no type lays claim to are seen too.
        var metadata = module.DotNetDirectory?.Metadata;
        if (metadata != null
            && metadata.TryGetStream<TablesStream>(out var tables)
            && metadata.TryGetStream<StringsStream>(out var strings))
        {
            foreach (var row in tables.GetTable<MethodDefinitionRow>(TableIndex.Method))
            {
                string name = strings.GetStringByIndex(row.Name);
                if (!IsPlausibleName(name))
                    return "a method name contains characters no compiler emits";

                Tally(name, frequencies);
                names++;
            }
        }

        if (names < SmallestSample)
            return null;

        var entropy = Entropy(frequencies);
        if (entropy < LowestEntropy || entropy > HighestEntropy)
            return "its type and method names do not read like names (entropy "
                + entropy.ToString("0.00", CultureInfo.InvariantCulture) + " bits per character)";

        return null;
    }

    private static bool IsPlausibleName(string name)
    {
        if (name == null)
            return false;

        foreach (var character in name)
        {
            switch (CharUnicodeInfo.GetUnicodeCategory(character))
            {
                // What the C# specification allows in an identifier.
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.LetterNumber:
                case UnicodeCategory.DecimalDigitNumber:
                case UnicodeCategory.ConnectorPunctuation:
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.Format:
                    continue;
            }

            if (CompilerPunctuation.IndexOf(character) < 0)
                return false;
        }

        return true;
    }

    private static void Tally(string text, Dictionary<char, int> frequencies)
    {
        foreach (var character in text)
        {
            frequencies.TryGetValue(character, out var seen);
            frequencies[character] = seen + 1;
        }
    }

    private static double Entropy(Dictionary<char, int> frequencies)
    {
        double total = 0;
        foreach (var count in frequencies.Values)
            total += count;
        if (total == 0)
            return 0;

        double entropy = 0;
        foreach (var count in frequencies.Values)
        {
            var share = count / total;
            entropy -= share * Math.Log2(share);
        }
        return entropy;
    }
}
#endif
