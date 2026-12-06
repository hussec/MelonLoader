using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kiln.Hosting;
using Kiln.Logging;
#if NET6_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace Kiln.Resolving;

/// <summary>
/// Finds assemblies the runtime cannot locate by itself. Two jobs: look in the folders addons live in,
/// and hand back an assembly that is already loaded when something asks for a different version of it,
/// so two mods built against different releases of a shared library still share one copy.
/// </summary>
public static class AssemblyProbe
{
    private sealed class SearchFolder
    {
        public string Path;
        public int Priority;
    }

    private static readonly object Gate = new object();
    private static readonly List<SearchFolder> Folders = new List<SearchFolder>();
    private static readonly Dictionary<string, List<Assembly>> Loaded = new Dictionary<string, List<Assembly>>(StringComparer.OrdinalIgnoreCase);
    private static readonly List<Func<string, Version, Assembly>> Resolvers = new List<Func<string, Version, Assembly>>();

    [ThreadStatic]
    private static HashSet<string> _resolving;

    private static bool _installed;

    /// <summary>
    /// Adds a custom resolver, asked after loaded assemblies and before the search folders.
    /// It receives the simple name and requested version, and returns null to pass.
    /// </summary>
    public static void AddResolver(Func<string, Version, Assembly> resolver)
    {
        if (resolver == null)
            return;
        lock (Gate)
            Resolvers.Add(resolver);
    }

    public static void RemoveResolver(Func<string, Version, Assembly> resolver)
    {
        lock (Gate)
            Resolvers.Remove(resolver);
    }

    /// <summary>Adds a folder to search. Lower priorities are searched first.</summary>
    public static void AddDirectory(string path, int priority = 0)
    {
        if (string.IsNullOrEmpty(path))
            return;

        path = System.IO.Path.GetFullPath(path);
        lock (Gate)
        {
            foreach (var folder in Folders)
                if (SamePath(folder.Path, path))
                    return;

            var index = Folders.Count;
            while (index > 0 && Folders[index - 1].Priority > priority)
                index--;
            Folders.Insert(index, new SearchFolder { Path = path, Priority = priority });
        }
    }

    public static void RemoveDirectory(string path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        path = System.IO.Path.GetFullPath(path);
        lock (Gate)
            Folders.RemoveAll(folder => SamePath(folder.Path, path));
    }

    /// <summary>True when an assembly with this simple name is loaded, or a file for it sits in a search folder.</summary>
    public static bool IsAvailable(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        lock (Gate)
        {
            if (Loaded.TryGetValue(name, out var known) && known.Count > 0)
                return true;
        }

        return Locate(name) != null;
    }

    internal static void Install()
    {
        if (_installed)
            return;
        _installed = true;

        var domain = AppDomain.CurrentDomain;
        domain.AssemblyLoad += (_, args) => Remember(args.LoadedAssembly);
        foreach (var assembly in domain.GetAssemblies())
            Remember(assembly);

#if NET6_0_OR_GREATER
        AssemblyLoadContext.Default.Resolving += (_, name) => Resolve(name.Name, name.Version);
#else
        domain.AssemblyResolve += (_, args) =>
        {
            var name = new AssemblyName(args.Name);
            return Resolve(name.Name, name.Version);
        };

        // Mono only raises AssemblyResolve after its own search has failed. The bootstrap's search hook
        // asks us first, which is what makes version unification possible on Mono.
        NativeBridge.InstallMonoHooks();
#endif
    }

    internal static Assembly Resolve(string name, Version version)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        // Loading a candidate can ask for the very assembly being resolved; answer "not here" rather than recurse.
        var active = _resolving ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!active.Add(name))
            return null;

        try
        {
            return FromLoaded(name, version) ?? FromResolvers(name, version) ?? FromFolders(name);
        }
        finally
        {
            active.Remove(name);
        }
    }

    private static void Remember(Assembly assembly)
    {
        string name;
        try
        {
            name = assembly.GetName().Name;
        }
        catch
        {
            return; // Dynamic assemblies can refuse to describe themselves.
        }

        lock (Gate)
        {
            if (!Loaded.TryGetValue(name, out var list))
                Loaded[name] = list = new List<Assembly>();
            if (!list.Contains(assembly))
                list.Add(assembly);
        }
    }

    private static Assembly FromLoaded(string name, Version version)
    {
        lock (Gate)
        {
            if (!Loaded.TryGetValue(name, out var list) || list.Count == 0)
                return null;

            if (version != null)
                foreach (var assembly in list)
                    if (assembly.GetName().Version == version)
                        return assembly;

            // No exact match: whichever copy arrived first speaks for the name.
            return list[0];
        }
    }

    private static Assembly FromResolvers(string name, Version version)
    {
        Func<string, Version, Assembly>[] resolvers;
        lock (Gate)
            resolvers = Resolvers.ToArray();

        foreach (var resolver in resolvers)
        {
            try
            {
                var found = resolver(name, version);
                if (found != null)
                    return found;
            }
            catch (Exception failure)
            {
                Log.Core.Error("An assembly resolver threw while looking for " + name + ":", failure);
            }
        }
        return null;
    }

    private static Assembly FromFolders(string name)
    {
        var path = Locate(name);
        if (path == null)
            return null;

        Log.Core.Debug("Resolved " + name + " from " + path);
        try
        {
#if NET6_0_OR_GREATER
            return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
#else
            return Assembly.LoadFrom(path);
#endif
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Found " + path + " but could not load it: " + failure.Message);
            return null;
        }
    }

    private static string Locate(string name)
    {
        string[] folders;
        lock (Gate)
        {
            folders = new string[Folders.Count];
            for (var i = 0; i < folders.Length; i++)
                folders[i] = Folders[i].Path;
        }

        foreach (var folder in folders)
        {
            foreach (var extension in new[] { ".dll", ".exe" })
            {
                var candidate = System.IO.Path.Combine(folder, name + extension);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        return null;
    }

    private static bool SamePath(string a, string b)
        => string.Equals(a, b, Platform.IsLinux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}
