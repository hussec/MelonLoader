using System.Collections.Generic;
using System.IO;

namespace Kiln.Il2CppGenerator.Caching;

/// <summary>The answer to "do the interop assemblies need rebuilding?", with the reason spelt out.</summary>
internal sealed class CacheDecision
{
    public bool UpToDate { get; }

    /// <summary>Why regeneration is needed, as the tail of a sentence. Null when up to date.</summary>
    public string Reason { get; }

    private CacheDecision(bool upToDate, string reason)
    {
        UpToDate = upToDate;
        Reason = reason;
    }

    public static CacheDecision Fresh() => new CacheDecision(true, null);

    public static CacheDecision Stale(string reason) => new CacheDecision(false, reason);
}

internal static class CacheCheck
{
    /// <summary>
    /// The existing assemblies are reused only when nobody asked for a rebuild, the inputs are exactly
    /// those of the last successful run, and every file that run produced is still in place.
    /// </summary>
    public static CacheDecision Decide(bool forceRegenerate, GeneratorState state, InputFingerprint current, string outputDirectory)
    {
        if (forceRegenerate)
            return CacheDecision.Stale("il2cpp.force_regenerate is switched on");

        if (state.Inputs.Count == 0 || state.Outputs.Count == 0)
            return CacheDecision.Stale("there is no record of them having been generated for this game");

        var changed = current.DifferencesFrom(state.Inputs);
        if (changed.Count > 0)
            return CacheDecision.Stale(Join(changed) + (changed.Count == 1 ? " has" : " have") + " changed since the last run");

        var missing = 0;
        foreach (var name in state.Outputs)
        {
            if (!File.Exists(Path.Combine(outputDirectory, name)))
                missing++;
        }

        if (missing > 0)
        {
            return CacheDecision.Stale(Describe.Count(missing, "assembly is", "assemblies are") + " missing from " + outputDirectory);
        }

        return CacheDecision.Fresh();
    }

    private static string Join(List<string> items)
    {
        if (items.Count == 1)
            return items[0];
        return string.Join(", ", items.GetRange(0, items.Count - 1)) + " and " + items[items.Count - 1];
    }
}
