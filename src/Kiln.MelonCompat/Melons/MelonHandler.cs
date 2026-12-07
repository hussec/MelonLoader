using System;
using System.Collections.Generic;
using System.Reflection;
using Kiln.Modding;
using MelonLoader.Utils;

namespace MelonLoader;

/// <summary>
/// The pre-0.6 way of loading melons by hand. Everything here is obsolete in MelonLoader itself and is
/// kept for mods that still call it.
/// </summary>
public static class MelonHandler
{
    [Obsolete("Use MelonEnvironment.PluginsDirectory instead. This will be removed in a future update.", true)]
    public static string PluginsDirectory => MelonEnvironment.PluginsDirectory;

    [Obsolete("Use MelonEnvironment.ModsDirectory instead. This will be removed in a future update.", true)]
    public static string ModsDirectory => MelonEnvironment.ModsDirectory;

    [Obsolete("Use 'MelonPlugin.RegisteredMelons' instead. This will be removed in a future update.", true)]
    public static List<MelonPlugin> Plugins => new List<MelonPlugin>(MelonTypeBase<MelonPlugin>.RegisteredMelons);

    [Obsolete("Use 'MelonMod.RegisteredMelons' instead. This will be removed in a future update.", true)]
    public static List<MelonMod> Mods => new List<MelonMod>(MelonTypeBase<MelonMod>.RegisteredMelons);

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromFile(string filelocation, bool is_plugin) => LoadFromFile(filelocation);

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromByteArray(byte[] filedata, string filelocation) => LoadFromByteArray(filedata, null, filelocation);

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromByteArray(byte[] filedata, string filelocation, bool is_plugin) => LoadFromByteArray(filedata, null, filelocation);

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromAssembly(Assembly asm, string filelocation, bool is_plugin) => LoadFromAssembly(asm, filelocation);

    [Obsolete("Use 'MelonBase.Hash' instead. This will be removed in a future update.", true)]
    public static string GetMelonHash(MelonBase melonBase) => melonBase.MelonAssembly.Hash;

    [Obsolete("Use 'MelonBase.RegisteredMelons.Exists(1)' instead. This will be removed in a future update.", true)]
    public static bool IsMelonAlreadyLoaded(string name) => IsPluginAlreadyLoaded(name) || IsModAlreadyLoaded(name);

    [Obsolete("Use 'MelonPlugin.RegisteredMelons.Exists(1)' instead. This will be removed in a future update.", true)]
    public static bool IsPluginAlreadyLoaded(string name) => Has(MelonTypeBase<MelonPlugin>.RegisteredMelons, name);

    [Obsolete("Use 'MelonMod.RegisteredMelons.Exists(1)' instead. This will be removed in a future update.", true)]
    public static bool IsModAlreadyLoaded(string name) => Has(MelonTypeBase<MelonMod>.RegisteredMelons, name);

    /// <summary>Loads and starts the melons in a file through Kiln's addon loader. The symbols path is not used.</summary>
    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromFile(string filepath, string symbolspath = null)
    {
        if (!string.IsNullOrEmpty(filepath))
            AddonLoader.LoadFile(filepath);
    }

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromByteArray(byte[] filedata, byte[] symbolsdata = null, string filepath = null)
    {
        var loaded = MelonAssembly.LoadRawMelonAssembly(filepath, filedata, symbolsdata);
        if (loaded != null)
            MelonBase.RegisterSorted(loaded.LoadedMelons);
    }

    [Obsolete("Use 'MelonBase.Load' and 'MelonBase.Register' instead. This will be removed in a future update.", true)]
    public static void LoadFromAssembly(Assembly asm, string filepath = null)
    {
        var loaded = MelonAssembly.LoadMelonAssembly(filepath, asm);
        if (loaded != null)
            MelonBase.RegisterSorted(loaded.LoadedMelons);
    }

    private static bool Has<T>(IEnumerable<T> melons, string name) where T : MelonBase
    {
        foreach (var melon in melons)
            if (melon.Info.Name == name)
                return true;
        return false;
    }
}
