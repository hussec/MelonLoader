using System;
using System.Collections.Generic;
using System.Reflection;
using Kiln.MelonCompat;
using Kiln.Resolving;

namespace MelonLoader.Resolver
{
    /// <summary>
    /// What a mod can say about how one assembly name should be resolved.
    /// </summary>
    /// <remarks>
    /// Consulted by Kiln's resolver after assemblies that are already loaded, so <see cref="Override"/>
    /// decides which file is loaded for a name but cannot displace a copy that is already in the process.
    /// </remarks>
    public class AssemblyResolveInfo
    {
        public Assembly Override = null;
        public Assembly Fallback = null;

        private readonly Dictionary<Version, Assembly> _versions = new Dictionary<Version, Assembly>();

        internal Assembly Resolve(Version requested)
        {
            if (Override != null)
                return Override;
            if (requested != null && GetVersionSpecific(requested, out Assembly exact))
                return exact;
            return Fallback;
        }

        public void SetVersionSpecific(Version version, Assembly assembly = null)
        {
            lock (_versions)
                _versions[version] = assembly;
        }

        public Assembly GetVersionSpecific(Version version)
            => GetVersionSpecific(version, out Assembly assembly) ? assembly : null;

        public bool GetVersionSpecific(Version version, out Assembly assembly)
        {
            lock (_versions)
                return _versions.TryGetValue(version, out assembly) && assembly != null;
        }
    }

    /// <summary>MelonLoader's assembly resolution API, on top of <c>Kiln.Resolving.AssemblyProbe</c>.</summary>
    public class MelonAssemblyResolver
    {
        public delegate void OnAssemblyLoadHandler(Assembly assembly);
        public delegate Assembly OnAssemblyResolveHandler(string name, Version version);

        /// <summary>Raised for every assembly loaded into the process after the layer attached.</summary>
        public static event OnAssemblyLoadHandler OnAssemblyLoad;

        /// <summary>Raised when an assembly cannot be found among those loaded; the first non-null answer is used.</summary>
        public static event OnAssemblyResolveHandler OnAssemblyResolve;

        public static void AddSearchDirectories(params string[] directories)
        {
            foreach (string directory in directories)
                AddSearchDirectory(directory);
        }

        public static void AddSearchDirectories(int priority, params string[] directories)
        {
            foreach (string directory in directories)
                AddSearchDirectory(directory, priority);
        }

        public static void AddSearchDirectories(params LemonTuple<string, int>[] directories)
        {
            foreach (var pair in directories)
                AddSearchDirectory(pair.Item1, pair.Item2);
        }

        public static void AddSearchDirectory(string path, int priority = 0) => AssemblyProbe.AddDirectory(path, priority);
        public static void RemoveSearchDirectory(string path) => AssemblyProbe.RemoveDirectory(path);

        public static AssemblyResolveInfo GetAssemblyResolveInfo(string name) => ResolverBridge.InfoFor(name);

        /// <summary>Records an assembly as the answer for its own name and version.</summary>
        public static void LoadInfoFromAssembly(Assembly assembly) => ResolverBridge.Record(assembly, true);

        internal static void RaiseLoad(Assembly assembly)
        {
            var handlers = OnAssemblyLoad;
            if (handlers == null)
                return;

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try { ((OnAssemblyLoadHandler)handler)(assembly); }
                catch (Exception failure) { Faults.Report(handler, failure); }
            }
        }

        internal static Assembly RaiseResolve(string name, Version version)
        {
            var handlers = OnAssemblyResolve;
            if (handlers == null)
                return null;

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    Assembly answer = ((OnAssemblyResolveHandler)handler)(name, version);
                    if (answer != null)
                        return answer;
                }
                catch (Exception failure)
                {
                    Faults.Report(handler, failure);
                }
            }
            return null;
        }
    }
}

namespace Kiln.MelonCompat
{
    using MelonLoader.Resolver;

    /// <summary>Plugs the MelonLoader resolver API into Kiln's probe as one more custom resolver.</summary>
    internal static class ResolverBridge
    {
        private static readonly Dictionary<string, AssemblyResolveInfo> Infos = new Dictionary<string, AssemblyResolveInfo>();

        internal static void Connect()
        {
            AssemblyProbe.AddResolver(Resolve);
            AppDomain.CurrentDomain.AssemblyLoad += (sender, args) => Record(args.LoadedAssembly, true);
        }

        internal static AssemblyResolveInfo InfoFor(string name)
        {
            lock (Infos)
            {
                if (!Infos.TryGetValue(name, out AssemblyResolveInfo info))
                    Infos[name] = info = new AssemblyResolveInfo();
                return info;
            }
        }

        internal static void Record(Assembly assembly, bool announce)
        {
            if (assembly == null)
                return;

            AssemblyName name;
            try { name = assembly.GetName(); }
            catch (Exception) { return; } // dynamic assemblies can refuse to describe themselves

            if (name.Version != null)
                InfoFor(name.Name).SetVersionSpecific(name.Version, assembly);
            if (announce)
                MelonAssemblyResolver.RaiseLoad(assembly);
        }

        private static Assembly Resolve(string name, Version version)
        {
            AssemblyResolveInfo info;
            lock (Infos)
                Infos.TryGetValue(name, out info);

            return info?.Resolve(version) ?? MelonAssemblyResolver.RaiseResolve(name, version);
        }
    }
}
