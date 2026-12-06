using System;
using System.Collections.Generic;
using System.IO;
using Mono.Cecil;

namespace Kiln.Tools.ApiDiff;

/// <summary>
/// Resolves assemblies by simple name from an ordered list of folders, ignoring versions - the same
/// way Kiln's own resolver treats mod references. Cecil's default resolver also looks in the working
/// directory and the GAC, which would make results depend on where the tool happens to be run.
/// </summary>
internal sealed class DirectoryResolver : IAssemblyResolver
{
    private readonly List<string> _folders = new List<string>();
    private readonly Dictionary<string, AssemblyDefinition> _loaded = new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);

    internal void AddFolder(string folder)
    {
        folder = Path.GetFullPath(folder);
        if (Directory.Exists(folder) && !_folders.Contains(folder))
            _folders.Add(folder);
    }

    /// <summary>Makes <paramref name="assembly"/> the answer for its own name, whatever the folders hold.</summary>
    internal void Pin(AssemblyDefinition assembly) => _loaded[assembly.Name.Name] = assembly;

    internal AssemblyDefinition Read(string path)
    {
        var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = this });
        Pin(assembly);
        return assembly;
    }

    public AssemblyDefinition Resolve(AssemblyNameReference name) => Resolve(name, new ReaderParameters { AssemblyResolver = this });

    public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
    {
        if (_loaded.TryGetValue(name.Name, out var known))
            return known;

        foreach (var folder in _folders)
        {
            foreach (var extension in new[] { ".dll", ".exe" })
            {
                var candidate = Path.Combine(folder, name.Name + extension);
                if (!File.Exists(candidate))
                    continue;

                parameters.AssemblyResolver ??= this;
                var assembly = AssemblyDefinition.ReadAssembly(candidate, parameters);
                _loaded[name.Name] = assembly;
                return assembly;
            }
        }

        throw new AssemblyResolutionException(name);
    }

    public void Dispose()
    {
        foreach (var assembly in _loaded.Values)
            assembly.Dispose();
        _loaded.Clear();
    }
}
