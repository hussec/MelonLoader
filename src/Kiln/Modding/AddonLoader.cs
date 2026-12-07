using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kiln.Events;
using Kiln.Logging;
using Kiln.Modding.Formats;
using Kiln.Resolving;
#if NET6_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace Kiln.Modding;

/// <summary>Finds addon files, loads them, and brings their addons to life in the right order.</summary>
public static class AddonLoader
{
    // Mods that were dropped into Plugins by mistake wait here until it is their turn.
    private static readonly List<LoadOrder.Item> HeldForModStage = new List<LoadOrder.Item>();

    private static bool _patchingOpen;
    private static bool _started;

    /// <summary>
    /// Loads one addon file after start-up, for tools that install mods while the game runs.
    /// Returns the tracked assembly, or null when the file could not be loaded.
    /// </summary>
    public static AddonAssembly LoadFile(string path)
    {
        var batch = new List<LoadOrder.Item>();
        var source = Inspect(path, null, batch);
        if (source != null)
            Activate(batch, announceAs: null);
        return source;
    }

    // ---- stages driven by the loader -----------------------------------------------------

    /// <summary>Makes everything in UserLibs resolvable and loads the managed libraries up front.</summary>
    internal static void LoadUserLibs()
    {
        var folder = Paths.UserLibsDirectory;
        if (!Directory.Exists(folder))
            return;

        AssemblyProbe.AddDirectory(folder);
        ExposeNativeLibraries(folder);

        foreach (var file in Directory.GetFiles(folder, "*.dll"))
        {
            try
            {
                LoadAssembly(file);
                Log.Core.Debug("Loaded library " + Path.GetFileName(file));
            }
            catch (BadImageFormatException)
            {
                // A native library: found by the operating system's loader when something asks for it.
            }
            catch (Exception failure)
            {
                Log.Core.Warn("Could not load library " + Path.GetFileName(file) + ": " + failure.Message);
            }
        }
    }

    internal static void LoadStage(AddonKind stage)
    {
        var folder = stage == AddonKind.Plugin ? Paths.PluginsDirectory : Paths.ModsDirectory;
        var batch = new List<LoadOrder.Item>();

        if (stage == AddonKind.Mod)
        {
            batch.AddRange(HeldForModStage);
            HeldForModStage.Clear();
        }

        foreach (var file in Enumerate(folder))
            Inspect(file, stage, batch);

        Activate(batch, announceAs: stage);
    }

    /// <summary>Applies automatic Harmony patches for everything loaded so far, and for anything loaded later.</summary>
    internal static void OpenPatching()
    {
        _patchingOpen = true;
        foreach (var addon in AddonRegistry.All)
            addon.ApplyPatches();
    }

    /// <summary>Applies automatic patches for plugins only: they need theirs before the game starts.</summary>
    internal static void PatchPlugins()
    {
        foreach (var plugin in AddonRegistry.Plugins)
            plugin.ApplyPatches();
    }

    internal static void MarkStarted()
    {
        _started = true;
        foreach (var addon in AddonRegistry.All)
            addon.Ready();
    }

    // ---- discovery -------------------------------------------------------------------------

    private static List<string> Enumerate(string folder)
    {
        var files = new List<string>();
        if (!Directory.Exists(folder))
            return files;

        AssemblyProbe.AddDirectory(folder);
        files.AddRange(Directory.GetFiles(folder, "*.dll"));

        if (KilnConfig.Active.Loader.ScanSubfolders)
            foreach (var child in Directory.GetDirectories(folder))
                EnumerateSubfolder(child, files);

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static void EnumerateSubfolder(string folder, List<string> files)
    {
        // "Disabled" is the conventional place to park a mod; dot-folders belong to tools.
        var name = Path.GetFileName(folder);
        if (name.Length == 0 || name[0] == '.' || name.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            return;

        var found = Directory.GetFiles(folder, "*.dll");
        if (found.Length > 0)
        {
            // Libraries shipped alongside a mod in its own folder must be resolvable too.
            AssemblyProbe.AddDirectory(folder);
            files.AddRange(found);
        }

        foreach (var child in Directory.GetDirectories(folder))
            EnumerateSubfolder(child, files);
    }

    /// <summary>
    /// Loads <paramref name="path"/> and adds the addons it declares to <paramref name="batch"/>.
    /// <paramref name="stage"/> is the folder's kind, or null when the file was loaded on request.
    /// </summary>
    private static AddonAssembly Inspect(string path, AddonKind? stage, List<LoadOrder.Item> batch)
    {
        var fileName = Path.GetFileName(path);
        Assembly assembly;
        try
        {
            path = Path.GetFullPath(path);
            assembly = LoadAssembly(path);
        }
        catch (BadImageFormatException)
        {
            // Native libraries belong in UserLibs. Say so, or a broken download looks like a mod that does nothing.
            Log.Core.Warn(fileName + " is not a .NET assembly, so there is nothing in it to load as a mod or plugin.");
            return null;
        }
        catch (Exception failure)
        {
            Log.Core.Error("Could not load " + fileName + ":", failure);
            return null;
        }

        if (AddonRegistry.FindAssembly(assembly) != null)
        {
            Log.Core.Warn(fileName + " is a second copy of " + assembly.GetName().Name + ", which is already loaded. Ignoring it.");
            return null;
        }

        List<AddonCandidate> candidates;
        try
        {
            candidates = Describe(assembly);
        }
        catch (Exception failure)
        {
            Log.Core.Error(fileName + " could not be read as an addon:", Unwrap(failure));
            return null;
        }

        if (candidates.Count == 0)
        {
            Log.Core.Debug(fileName + " declares no addons; treating it as a library.");
            return null;
        }

        var source = AddonRegistry.Track(assembly, path);
        KilnEvents.AddonAssemblyLoaded.Raise(source);

        foreach (var candidate in candidates)
        {
            var item = new LoadOrder.Item { AssemblyName = source.Name, Candidate = candidate, Source = source };

            if (stage == AddonKind.Plugin && candidate.Kind == AddonKind.Mod)
            {
                Log.Core.Warn(candidate.Info.Name + " is a mod but sits in the Plugins folder. It will load with the mods; move it to Mods to silence this.");
                HeldForModStage.Add(item);
                continue;
            }

            if (stage == AddonKind.Mod && candidate.Kind == AddonKind.Plugin)
                Log.Core.Warn(candidate.Info.Name + " is a plugin but sits in the Mods folder, so it has already missed the early start-up moments. Move it to Plugins.");

            batch.Add(item);
        }

        return source;
    }

    private static List<AddonCandidate> Describe(Assembly assembly)
    {
        var candidates = new List<AddonCandidate>();
        foreach (var format in AddonFormats.Snapshot())
        {
            var described = format.Describe(assembly);
            if (described != null)
                candidates.AddRange(described);

            // The first format that recognises the file owns it.
            if (candidates.Count > 0)
                break;
        }
        return candidates;
    }

    // ---- activation ------------------------------------------------------------------------

    private static void Activate(List<LoadOrder.Item> batch, AddonKind? announceAs)
    {
        var accepted = new List<LoadOrder.Item>();
        foreach (var item in batch)
        {
            var reason = RequirementCheck.Failure(item.Candidate.Requirements);
            if (reason == null)
            {
                var missing = RequirementCheck.MissingDependencies(item.Candidate.Requirements);
                if (missing.Count > 0)
                    reason = "it needs " + string.Join(", ", missing.ToArray()) + ", which " + (missing.Count == 1 ? "is" : "are") + " not installed";
            }

            if (reason != null)
                Log.Core.Warn("Skipping " + item.Candidate.Info.Name + " (" + item.Source.Name + ".dll): " + reason + ".");
            else
                accepted.Add(item);
        }

        var loaded = new List<KilnAddon>();
        foreach (var item in LoadOrder.Sort(accepted))
        {
            var addon = Create(item);
            if (addon != null)
                loaded.Add(addon);
        }

        if (announceAs.HasValue)
            Announce(announceAs.Value, loaded);

        foreach (var addon in loaded)
        {
            if (_patchingOpen)
                addon.ApplyPatches();
            if (_started)
                addon.Ready();
        }
    }

    private static KilnAddon Create(LoadOrder.Item item)
    {
        var candidate = item.Candidate;
        KilnAddon addon;
        try
        {
            addon = candidate.Create();
            if (addon == null)
                throw new InvalidOperationException("The format returned no instance.");
        }
        catch (Exception failure)
        {
            Log.Core.Error("Could not create " + candidate.Info.Name + ":", Unwrap(failure));
            return null;
        }

        addon.Bind(candidate, item.Source);
        AddonRegistry.Add(addon);

        if (!addon.Load())
        {
            AddonRegistry.Remove(addon);
            return null;
        }

        KilnEvents.AddonRegistered.Raise(addon);
        return addon;
    }

    private static void Announce(AddonKind kind, List<KilnAddon> loaded)
    {
        var noun = kind == AddonKind.Plugin ? "plugin" : "mod";
        Log.Rule();

        if (loaded.Count == 0)
        {
            Log.Core.Info("No " + noun + "s loaded.");
        }
        else
        {
            Log.Core.Info(loaded.Count + " " + noun + (loaded.Count == 1 ? "" : "s") + " loaded:");
            foreach (var addon in loaded)
            {
                var line = "  " + addon.Colour.Paint(addon.Info.Name) + " v" + addon.Info.Version;
                if (addon.Info.Author != null)
                    line += " by " + addon.AuthorColour.Paint(addon.Info.Author);
                Log.Core.Info(line);

                if (addon.Source.Hash.Length > 0)
                    Log.Core.Info(Argb.Grey, "    " + addon.Source.Name + ".dll  sha256 " + addon.Source.Hash);
            }
        }

        Log.Rule();
    }

    // ---- helpers ---------------------------------------------------------------------------

    private static Assembly LoadAssembly(string path)
    {
#if NET6_0_OR_GREATER
        return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
#else
        return Assembly.LoadFrom(path);
#endif
    }

    private static void ExposeNativeLibraries(string folder)
    {
#if WINDOWS
        // Lets [DllImport] find native libraries dropped into UserLibs. Other systems only read their
        // library path at process start, so there native libraries must sit beside the game instead.
        try
        {
            var current = Environment.GetEnvironmentVariable("PATH") ?? "";
            Environment.SetEnvironmentVariable("PATH", folder + Path.PathSeparator + current);
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Could not add UserLibs to PATH: " + failure.Message);
        }
#endif
    }

    private static Exception Unwrap(Exception failure)
    {
        while (failure is TargetInvocationException && failure.InnerException != null)
            failure = failure.InnerException;
        return failure;
    }
}
