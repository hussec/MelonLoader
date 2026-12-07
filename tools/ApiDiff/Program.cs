using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Kiln.Tools.ApiDiff;

internal static class Program
{
    private const string Usage = @"ApiDiff - keeps a drop-in replacement assembly honest.

  ApiDiff surface --original <dll> --shim <dll> [options]
      Lists every public or protected type and member of the original that the shim lacks or declares
      differently. Type forwards in the shim are followed. Exit code 1 when anything is unexplained.
        --omissions <file>        things left out on purpose: 'pattern | reason' per line
        --search-original <dir>   extra folder for the original's dependencies (repeatable)
        --search-shim <dir>       extra folder for the shim's dependencies (repeatable)
        --label <text>            heading for the summary
        --update <file.md>        rewrite the block between <!-- apidiff:NAME --> and <!-- /apidiff:NAME -->
        --section <NAME>          which block --update rewrites (default: the label)
        --extras                  also list what only the shim has
        --quiet                   print the summary only

  ApiDiff refs --consumer <dll> --shim <dll> [options]
      Binds everything the consumer uses from the shim's assembly name against the shim.
      Exit code 1 when anything fails to bind.
        --search <dir>            extra folder for dependencies (repeatable)
        --list                    print every reference that bound, not just the failures

  ApiDiff dump --assembly <dll> [--search <dir>]
      Prints the public surface of one assembly.
";

    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Write(Usage);
            return 2;
        }

        try
        {
            var options = new Options(args.Skip(1).ToArray());
            switch (args[0])
            {
                case "surface": return CompareSurfaces(options);
                case "refs": return CheckReferences(options);
                case "dump": return Dump(options);
                default:
                    Console.Write(Usage);
                    return 2;
            }
        }
        catch (Exception failure) when (failure is ArgumentException || failure is IOException || failure is FormatException || failure is Mono.Cecil.AssemblyResolutionException)
        {
            Console.Error.WriteLine("error: " + failure.Message);
            if (failure is Mono.Cecil.AssemblyResolutionException)
                Console.Error.WriteLine("       Point a --search option at the folder holding that assembly (for framework assemblies, the reference pack).");
            return 2;
        }
    }

    private static Surface ReadSurface(string path, IEnumerable<string> extraFolders)
    {
        var resolver = new DirectoryResolver();
        resolver.AddFolder(Path.GetDirectoryName(Path.GetFullPath(path)));
        foreach (var folder in extraFolders)
            resolver.AddFolder(folder);
        return Surface.Read(resolver.Read(path));
    }

    private static int CompareSurfaces(Options options)
    {
        var original = ReadSurface(options.Required("original"), options.All("search-original"));
        var shim = ReadSurface(options.Required("shim"), options.All("search-shim"));
        var omissions = Omissions.Load(options.Single("omissions"));
        var label = options.Single("label") ?? Path.GetFileName(options.Required("shim"));

        var diff = SurfaceDiff.Compare(original, shim, omissions);

        if (!options.Has("quiet"))
        {
            foreach (var finding in diff.Findings.Where(f => f.Excuse == null))
                Console.WriteLine("UNEXPLAINED  " + Describe(finding));

            if (options.Has("extras"))
                foreach (var extra in diff.Extras)
                    Console.WriteLine("shim-only    " + extra);
        }

        Console.WriteLine(diff.Summary(label));

        foreach (var rule in omissions.Rules.Where(r => r.TypesCovered == 0 && r.MembersCovered == 0))
            Console.WriteLine("note: omission rule '" + rule.Pattern + "' matched nothing and can be removed.");

        var document = options.Single("update");
        if (document != null)
            UpdateDocument(document, options.Single("section") ?? label, Markdown(diff, omissions));

        return diff.Clean ? 0 : 1;
    }

    private static string Describe(SurfaceDiff.Finding finding)
        => finding.Type + (finding.Member == null ? "" : "\n    " + finding.Member) + "\n    -> " + finding.Problem;

    private static string Markdown(SurfaceDiff diff, Omissions omissions)
    {
        var text = new StringBuilder();
        text.AppendLine("| | In the original | Matched exactly | Deliberately omitted | Unexplained |");
        text.AppendLine("|---|---:|---:|---:|---:|");
        text.AppendLine("| Types | " + diff.TypesTotal + " | " + diff.TypesMatched + " | " + diff.TypesOmitted + " | " + diff.TypesWrong + " |");
        text.AppendLine("| Members | " + diff.MembersTotal + " | " + diff.MembersMatched + " | " + diff.MembersOmitted + " | " + diff.MembersWrong + " |");
        text.AppendLine();
        text.AppendLine("Of the original's surface, " + diff.ForwardedTypes + " types and " + diff.ForwardedMembers + " members are library types that MelonLoader.dll forwards to Harmony, Cecil, MonoMod and Tomlet. The layer forwards the same names to the copies Kiln ships, and they are compared member by member like everything else.");
        text.AppendLine();
        text.AppendLine("| Omitted (pattern) | Types | Members | Why |");
        text.AppendLine("|---|---:|---:|---|");
        foreach (var rule in omissions.Rules)
        {
            if (rule.TypesCovered == 0 && rule.MembersCovered == 0)
                continue;
            text.AppendLine("| `" + rule.Pattern.Replace("|", "\\|") + "` | " + rule.TypesCovered + " | " + rule.MembersCovered + " | " + rule.Reason.Replace("|", "\\|") + " |");
        }
        return text.ToString();
    }

    private static void UpdateDocument(string path, string section, string content)
    {
        var open = "<!-- apidiff:" + section + " -->";
        var close = "<!-- /apidiff:" + section + " -->";
        var document = File.ReadAllText(path);

        var start = document.IndexOf(open, StringComparison.Ordinal);
        var end = document.IndexOf(close, StringComparison.Ordinal);
        if (start < 0 || end < start)
            throw new FormatException(path + " has no " + open + " ... " + close + " block.");

        document = document.Substring(0, start + open.Length) + "\n" + content + document.Substring(end);
        File.WriteAllText(path, document);
        Console.WriteLine("updated " + path + " (" + section + ")");
    }

    private static int CheckReferences(Options options)
    {
        var shimPath = Path.GetFullPath(options.Required("shim"));
        var consumerPath = Path.GetFullPath(options.Required("consumer"));

        // The shim's folder goes first so its name resolves to it and never to an original lying nearby.
        var resolver = new DirectoryResolver();
        resolver.AddFolder(Path.GetDirectoryName(shimPath));
        foreach (var folder in options.All("search"))
            resolver.AddFolder(folder);

        var shim = resolver.Read(shimPath);
        var consumer = resolver.Read(consumerPath);

        var check = ReferenceCheck.Run(consumer, shim.Name.Name);

        if (options.Has("list"))
            foreach (var line in check.Bound.OrderBy(l => l, StringComparer.Ordinal))
                Console.WriteLine("  ok  " + line);

        foreach (var failure in check.Failures)
            Console.WriteLine("  FAIL  " + failure);

        Console.WriteLine(Path.GetFileName(consumerPath) + " against " + shim.Name.Name + " " + shim.Name.Version + " (" + Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(shimPath))) + ")");
        Console.WriteLine("  " + check.Types + " type references, " + check.Members + " member references, "
            + check.NamedArguments + " named attribute arguments, " + check.Overrides + " overrides checked");
        if (check.Unverifiable > 0)
            Console.WriteLine("  " + check.Unverifiable + " overrides could not be followed to the end of their base chain (add --search folders)");
        Console.WriteLine(check.Failures.Count == 0 ? "  all resolved" : "  " + check.Failures.Count + " FAILED to resolve");

        return check.Failures.Count == 0 ? 0 : 1;
    }

    private static int Dump(Options options)
    {
        var surface = ReadSurface(options.Required("assembly"), options.All("search"));
        foreach (var type in surface.Types.Values.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            Console.WriteLine(type.Name + "   [" + type.Shape + "]" + (type.ForwardedTo == null ? "" : "   -> " + type.ForwardedTo));
            foreach (var member in type.Members.Values.OrderBy(m => m.Key, StringComparer.Ordinal))
                Console.WriteLine("    " + member.Modifiers + " " + member.Key);
        }
        return 0;
    }

    /// <summary>Minimal "--name value" parsing; a name may repeat.</summary>
    private sealed class Options
    {
        private readonly Dictionary<string, List<string>> _values = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        internal Options(string[] args)
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException("Unexpected argument '" + args[i] + "'.");

                var name = args[i].Substring(2);
                if (!_values.TryGetValue(name, out var list))
                    _values[name] = list = new List<string>();
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    list.Add(args[++i]);
            }
        }

        internal bool Has(string name) => _values.ContainsKey(name);
        internal IEnumerable<string> All(string name) => _values.TryGetValue(name, out var list) ? list : Enumerable.Empty<string>();
        internal string Single(string name) => All(name).LastOrDefault();
        internal string Required(string name) => Single(name) ?? throw new ArgumentException("--" + name + " is required.");
    }
}
