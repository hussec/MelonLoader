using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Kiln.Modding;

/// <summary>A file loaded from Mods or Plugins, together with the addons it turned out to contain.</summary>
public sealed class AddonAssembly
{
    private readonly List<KilnAddon> _addons = new List<KilnAddon>();
    private bool _autoPatchClaimed;

    public Assembly Assembly { get; }

    /// <summary>The assembly's simple name.</summary>
    public string Name { get; }

    /// <summary>Full path of the file, or null for assemblies registered from memory.</summary>
    public string Location { get; }

    /// <summary>SHA-256 of the file as lowercase hex, so users and mod authors can confirm which build is running.</summary>
    public string Hash { get; }

    public ReadOnlyCollection<KilnAddon> Addons => _addons.AsReadOnly();

    internal AddonAssembly(Assembly assembly, string location)
    {
        Assembly = assembly;
        Name = assembly.GetName().Name;
        Location = location;
        Hash = ComputeHash(location);
    }

    internal void Attach(KilnAddon addon) => _addons.Add(addon);

    internal void Detach(KilnAddon addon) => _addons.Remove(addon);

    /// <summary>
    /// Harmony's PatchAll works on a whole assembly. When one file holds several addons, only the first
    /// may run it, or every patch would be applied once per addon.
    /// </summary>
    internal bool ClaimAutoPatch()
    {
        if (_autoPatchClaimed)
            return false;
        _autoPatchClaimed = true;
        return true;
    }

    private static string ComputeHash(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return "";

        try
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var digest = sha.ComputeHash(stream);
                var text = new StringBuilder(digest.Length * 2);
                foreach (var b in digest)
                    text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }
        catch (Exception)
        {
            // The hash is informational; an unreadable file will fail loudly elsewhere if it matters.
            return "";
        }
    }

    public override string ToString() => Name;
}
