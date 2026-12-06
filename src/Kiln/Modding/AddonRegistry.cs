using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;

namespace Kiln.Modding;

/// <summary>Every addon and addon assembly Kiln currently has loaded.</summary>
public static class AddonRegistry
{
    private static readonly object Gate = new object();
    private static readonly List<KilnAddon> Addons = new List<KilnAddon>();
    private static readonly List<AddonAssembly> Sources = new List<AddonAssembly>();

    /// <summary>Loaded addons, in load order.</summary>
    public static ReadOnlyCollection<KilnAddon> All
    {
        get { lock (Gate) return new List<KilnAddon>(Addons).AsReadOnly(); }
    }

    public static ReadOnlyCollection<AddonAssembly> Assemblies
    {
        get { lock (Gate) return new List<AddonAssembly>(Sources).AsReadOnly(); }
    }

    public static IEnumerable<KilnMod> Mods => OfKind<KilnMod>();
    public static IEnumerable<KilnPlugin> Plugins => OfKind<KilnPlugin>();

    /// <summary>The loaded addon of type <typeparamref name="T"/>, or null.</summary>
    public static T Get<T>() where T : KilnAddon
    {
        lock (Gate)
        {
            foreach (var addon in Addons)
                if (addon is T match)
                    return match;
        }
        return null;
    }

    /// <summary>Finds an addon by display name or identifier, ignoring case.</summary>
    public static KilnAddon Find(string nameOrId)
    {
        if (string.IsNullOrEmpty(nameOrId))
            return null;

        lock (Gate)
        {
            foreach (var addon in Addons)
                if (string.Equals(addon.Info.Name, nameOrId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(addon.Info.Id, nameOrId, StringComparison.OrdinalIgnoreCase))
                    return addon;
        }
        return null;
    }

    public static AddonAssembly FindAssembly(Assembly assembly)
    {
        if (assembly == null)
            return null;

        lock (Gate)
        {
            foreach (var source in Sources)
                if (source.Assembly == assembly)
                    return source;
        }
        return null;
    }

    public static AddonAssembly FindAssembly(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        lock (Gate)
        {
            foreach (var source in Sources)
                if (string.Equals(source.Name, name, StringComparison.OrdinalIgnoreCase))
                    return source;
        }
        return null;
    }

    /// <summary>The first addon defined in <paramref name="assembly"/>: who a log line or failure belongs to.</summary>
    internal static KilnAddon FirstIn(Assembly assembly)
    {
        var source = FindAssembly(assembly);
        if (source == null)
            return null;

        var addons = source.Addons;
        return addons.Count == 0 ? null : addons[0];
    }

    internal static AddonAssembly Track(Assembly assembly, string location)
    {
        lock (Gate)
        {
            foreach (var existing in Sources)
                if (existing.Assembly == assembly)
                    return existing;

            var source = new AddonAssembly(assembly, location);
            Sources.Add(source);
            return source;
        }
    }

    internal static void Add(KilnAddon addon)
    {
        lock (Gate)
        {
            Addons.Add(addon);
            addon.Source.Attach(addon);
        }
    }

    internal static void Remove(KilnAddon addon)
    {
        lock (Gate)
        {
            Addons.Remove(addon);
            addon.Source.Detach(addon);
        }
    }

    private static IEnumerable<T> OfKind<T>() where T : KilnAddon
    {
        foreach (var addon in All)
            if (addon is T match)
                yield return match;
    }
}
