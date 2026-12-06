using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Kiln.Tools.ApiDiff;

/// <summary>
/// The list of things left out on purpose. One rule per line: <c>pattern | reason</c>. A pattern is a
/// type name, or <c>Type::member key</c>, with <c>*</c> standing for any run of characters. A rule that
/// matches a type also covers its members. Lines starting with # are comments.
/// </summary>
internal sealed class Omissions
{
    internal sealed class Rule
    {
        public string Pattern;
        public string Reason;
        public Regex Matcher;
        public int TypesCovered;
        public int MembersCovered;
        public readonly List<string> Examples = new List<string>();
    }

    public readonly List<Rule> Rules = new List<Rule>();

    internal static Omissions Load(string path)
    {
        var omissions = new Omissions();
        if (path == null)
            return omissions;

        var number = 0;
        foreach (var raw in File.ReadAllLines(path))
        {
            number++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var bar = line.IndexOf(" | ", StringComparison.Ordinal);
            if (bar < 0)
                throw new FormatException(path + "(" + number + "): expected 'pattern | reason'.");

            var pattern = line.Substring(0, bar).Trim();
            omissions.Rules.Add(new Rule
            {
                Pattern = pattern,
                Reason = line.Substring(bar + 3).Trim(),
                Matcher = new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.CultureInvariant),
            });
        }
        return omissions;
    }

    /// <summary>The first rule covering this type or member, or null. <paramref name="memberKey"/> is null for a type.</summary>
    internal Rule Find(string typeName, string memberKey)
    {
        foreach (var rule in Rules)
        {
            if (memberKey != null && rule.Matcher.IsMatch(typeName + "::" + memberKey))
                return rule;
            if (MatchesTypeOrOuter(rule, typeName))
                return rule;
        }
        return null;
    }

    // A rule naming a type covers the types nested in it as well.
    private static bool MatchesTypeOrOuter(Rule rule, string typeName)
    {
        while (true)
        {
            if (rule.Matcher.IsMatch(typeName))
                return true;
            var slash = typeName.LastIndexOf('/');
            if (slash < 0)
                return false;
            typeName = typeName.Substring(0, slash);
        }
    }
}
