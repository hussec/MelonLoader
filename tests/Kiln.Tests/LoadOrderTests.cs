using System.Collections.Generic;
using System.Linq;
using Kiln.Modding;

namespace Kiln.Tests;

internal static class LoadOrderTests
{
    internal static void Run()
    {
        Check.Section("Load order");

        Check.Equal("b,a,c", Sorted(Item("a", 0), Item("b", -5), Item("c", 10)), "lower priority values load first");
        Check.Equal("a,b,c", Sorted(Item("a", 0), Item("b", 0), Item("c", 0)), "equal priorities keep discovery order");
        Check.Equal("lib,early", Sorted(Item("early", -100, needs: "lib"), Item("lib", 100)), "a dependency loads first even when its priority says otherwise");
        Check.Equal("core,mid,top", Sorted(Item("top", 0, needs: "mid"), Item("mid", 0, needs: "core"), Item("core", 0)), "dependency chains resolve transitively");
        Check.Equal("opt,user", Sorted(Item("user", 0, optional: "opt"), Item("opt", 0)), "optional dependencies order too");
        Check.Equal("user", Sorted(Item("user", 0, optional: "absent")), "an absent optional dependency is ignored");

        var cyclic = Sorted(Item("a", 0, needs: "b"), Item("b", 0, needs: "a"));
        Check.That(cyclic == "b,a" || cyclic == "a,b", "a dependency cycle still yields every item once: " + cyclic);
    }

    private static string Sorted(params LoadOrder.Item[] items)
        => string.Join(",", LoadOrder.Sort(items.ToList()).Select(item => item.AssemblyName));

    private static LoadOrder.Item Item(string name, int priority, string needs = null, string optional = null)
    {
        var candidate = new AddonCandidate { Info = new AddonInfo(name, "1.0.0", null), Priority = priority };
        if (needs != null)
            candidate.Requirements.Dependencies.Add(needs);
        if (optional != null)
            candidate.Requirements.OptionalDependencies.Add(optional);
        return new LoadOrder.Item { AssemblyName = name, Candidate = candidate };
    }
}
