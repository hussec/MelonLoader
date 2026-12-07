using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Kiln.Tools.ApiDiff;

/// <summary>Lists what the reference assembly offers that the candidate does not, or offers differently.</summary>
internal sealed class SurfaceDiff
{
    internal sealed class Finding
    {
        public string Type;
        public string Member;   // null when the finding is about the type itself
        public string Problem;
        public Omissions.Rule Excuse;
    }

    public int TypesTotal, TypesMatched, TypesOmitted, TypesWrong;
    public int MembersTotal, MembersMatched, MembersOmitted, MembersWrong;
    public int ExtraTypes, ExtraMembers;

    /// <summary>
    /// How much of the reference surface is third-party library types it merely forwards. Reported
    /// separately so the totals do not flatter the part that had to be written.
    /// </summary>
    public int ForwardedTypes, ForwardedMembers;

    public readonly List<Finding> Findings = new List<Finding>();
    public readonly List<string> Extras = new List<string>();

    internal static SurfaceDiff Compare(Surface reference, Surface candidate, Omissions omissions)
    {
        var diff = new SurfaceDiff();

        foreach (var type in reference.Types.Values.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            diff.TypesTotal++;
            diff.MembersTotal += type.Members.Count;
            if (type.ForwardedTo != null)
            {
                diff.ForwardedTypes++;
                diff.ForwardedMembers += type.Members.Count;
            }

            if (!candidate.Types.TryGetValue(type.Name, out var other))
            {
                var excuse = omissions.Find(type.Name, null);
                diff.Report(type.Name, null, "missing", excuse);
                diff.CountType(excuse);
                foreach (var member in type.Members.Values)
                    diff.CountMember(omissions.Find(type.Name, member.Key) ?? excuse);
                continue;
            }

            if (type.Shape != other.Shape)
            {
                var excuse = omissions.Find(type.Name, null);
                diff.Report(type.Name, null, "declared differently\n      original: " + type.Shape + "\n      shim:     " + other.Shape, excuse);
                diff.CountType(excuse);
            }
            else
            {
                diff.TypesMatched++;
            }

            foreach (var member in type.Members.Values.OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                string problem = null;
                if (!other.Members.TryGetValue(member.Key, out var match))
                {
                    var similar = other.Members.Values.Where(m => m.Family == member.Family).Select(m => m.Modifiers + " " + m.Key).ToArray();
                    problem = similar.Length == 0
                        ? "missing"
                        : "missing with this signature; the shim has\n      " + string.Join("\n      ", similar);
                }
                else if (member.Modifiers != match.Modifiers)
                {
                    problem = "modifiers differ: original '" + member.Modifiers + "', shim '" + match.Modifiers + "'";
                }
                else if (member.ScopedKey != match.ScopedKey)
                {
                    problem = "a type in the signature comes from a different assembly\n      original: " + member.ScopedKey + "\n      shim:     " + match.ScopedKey;
                }

                if (problem == null)
                {
                    diff.MembersMatched++;
                    continue;
                }

                var excuse = omissions.Find(type.Name, member.Key);
                diff.Report(type.Name, member.Modifiers + " " + member.Key, problem, excuse);
                diff.CountMember(excuse);
            }

            // Anything extra that an implementer must supply breaks consumers just as surely as a gap does.
            foreach (var extra in other.Members.Values)
            {
                if (type.Members.ContainsKey(extra.Key))
                    continue;

                diff.ExtraMembers++;
                diff.Extras.Add(type.Name + "::" + extra.Key);
                if (extra.MustBeImplemented)
                {
                    diff.Report(type.Name, extra.Modifiers + " " + extra.Key, "exists only in the shim and is abstract, so existing subclasses would fail to load", null);
                    diff.MembersWrong++;
                }
            }
        }

        foreach (var type in candidate.Types.Values)
        {
            if (reference.Types.ContainsKey(type.Name))
                continue;
            diff.ExtraTypes++;
            diff.Extras.Add(type.Name);
        }

        diff.Extras.Sort(StringComparer.Ordinal);
        return diff;
    }

    public bool Clean => TypesWrong == 0 && MembersWrong == 0;

    private void Report(string type, string member, string problem, Omissions.Rule excuse)
    {
        Findings.Add(new Finding { Type = type, Member = member, Problem = problem, Excuse = excuse });
        if (excuse != null && excuse.Examples.Count < 4)
            excuse.Examples.Add(member == null ? type : type + "::" + member);
    }

    private void CountType(Omissions.Rule excuse)
    {
        if (excuse == null)
            TypesWrong++;
        else
        {
            TypesOmitted++;
            excuse.TypesCovered++;
        }
    }

    private void CountMember(Omissions.Rule excuse)
    {
        if (excuse == null)
        {
            MembersWrong++;
            return;
        }

        MembersOmitted++;
        excuse.MembersCovered++;
    }

    internal string Summary(string label)
    {
        var text = new StringBuilder();
        text.AppendLine(label);
        text.AppendLine("  types:   " + TypesTotal + " in original, " + TypesMatched + " matched, " + TypesOmitted + " deliberately omitted, " + TypesWrong + " unexplained");
        text.AppendLine("  members: " + MembersTotal + " in original, " + MembersMatched + " matched, " + MembersOmitted + " deliberately omitted, " + MembersWrong + " unexplained");
        text.AppendLine("  of the original's surface, " + ForwardedTypes + " types and " + ForwardedMembers + " members are library types it forwards (Harmony, Cecil, MonoMod, Tomlet)");
        text.Append("  shim-only: " + ExtraTypes + " types, " + ExtraMembers + " members");
        return text.ToString();
    }
}
