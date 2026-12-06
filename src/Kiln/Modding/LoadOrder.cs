using System;
using System.Collections.Generic;

namespace Kiln.Modding;

/// <summary>
/// Orders a batch of addons so that dependencies come before their dependants and, within that,
/// lower priorities come first.
/// </summary>
internal static class LoadOrder
{
    internal sealed class Item
    {
        public string AssemblyName;
        public AddonCandidate Candidate;
        public AddonAssembly Source;
    }

    internal static List<Item> Sort(List<Item> items)
    {
        // Priority first; List.Sort is unstable, so the original index breaks ties and keeps the result repeatable.
        var position = new Dictionary<Item, int>();
        for (var i = 0; i < items.Count; i++)
            position[items[i]] = i;

        var byPriority = new List<Item>(items);
        byPriority.Sort((a, b) =>
        {
            var order = a.Candidate.Priority.CompareTo(b.Candidate.Priority);
            return order != 0 ? order : position[a].CompareTo(position[b]);
        });

        var byAssembly = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in byPriority)
        {
            if (!byAssembly.TryGetValue(item.AssemblyName, out var list))
                byAssembly[item.AssemblyName] = list = new List<Item>();
            list.Add(item);
        }

        // Depth-first walk in priority order: an item is emitted after everything it depends on.
        var result = new List<Item>(items.Count);
        var state = new Dictionary<Item, int>(); // 1 = on the stack, 2 = emitted

        foreach (var item in byPriority)
            Visit(item, byAssembly, state, result);

        return result;
    }

    private static void Visit(Item item, Dictionary<string, List<Item>> byAssembly, Dictionary<Item, int> state, List<Item> result)
    {
        if (state.TryGetValue(item, out var seen))
        {
            // seen == 1 means a dependency cycle. There is no right order for one, so the cycle is cut
            // here and the addons involved load in priority order.
            return;
        }

        state[item] = 1;

        var needs = item.Candidate.Requirements;
        VisitNamed(needs.Dependencies, item, byAssembly, state, result);
        VisitNamed(needs.OptionalDependencies, item, byAssembly, state, result);

        state[item] = 2;
        result.Add(item);
    }

    private static void VisitNamed(List<string> names, Item dependant, Dictionary<string, List<Item>> byAssembly, Dictionary<Item, int> state, List<Item> result)
    {
        foreach (var name in names)
        {
            if (string.IsNullOrEmpty(name) || !byAssembly.TryGetValue(name, out var providers))
                continue;

            foreach (var provider in providers)
                if (!ReferenceEquals(provider, dependant))
                    Visit(provider, byAssembly, state, result);
        }
    }
}
