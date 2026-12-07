using System;
using System.Collections.Generic;
using System.Reflection;
using Kiln.Game;
using Kiln.Logging;
using Kiln.Modding;
using Kiln.Modding.Formats;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>
/// Teaches Kiln's addon loader to recognise assemblies written for MelonLoader.
/// </summary>
/// <remarks>
/// The format only translates: MelonLoader's attributes become an <see cref="AddonCandidate"/> and its
/// requirements, and Kiln decides whether the addon may load. The exceptions are requirements Kiln has
/// no notion of (a MelonLoader version, a MelonLoader build hash, CPU bitness); those are judged here.
/// </remarks>
internal sealed class MelonFormat : IAddonFormat
{
    public string Name => "MelonLoader";

    public IEnumerable<AddonCandidate> Describe(Assembly assembly)
    {
        // The common case is a library or a native Kiln addon: answer without touching anything else.
        if (!assembly.IsDefined(typeof(MelonInfoAttribute), false) && !MelonAssembly.HasCustomResolvers)
            return null;

        // As in MelonLoader, the melon objects are created now, before any of them is started.
        var melonAssembly = MelonAssembly.LoadMelonAssembly(null, assembly, true);

        var candidates = new List<AddonCandidate>();
        foreach (var melon in melonAssembly.LoadedMelons)
        {
            if (melon.Registered || melon.Driver != null)
                continue;

            string refusal = RefusalKilnCannotExpress(melon);
            if (refusal != null)
            {
                Log.Core.Warn("Skipping " + melon.Info.Name + " (" + assembly.GetName().Name + ".dll): " + refusal + ".");
                continue;
            }

            candidates.Add(Describe(melon));
        }

        return candidates;
    }

    /// <summary>Builds the Kiln description of one melon. Also used for melons registered by hand.</summary>
    internal static AddonCandidate Describe(MelonBase melon)
    {
        var info = melon.Info;
        var assembly = melon.MelonAssembly.Assembly;

        var candidate = new AddonCandidate
        {
            Kind = melon.IsPlugin ? AddonKind.Plugin : AddonKind.Mod,
            Type = melon.GetType(),
            Info = new AddonInfo(string.IsNullOrEmpty(info.Name) ? assembly.GetName().Name : info.Name, info.Version, info.Author, info.DownloadLink, melon.ID),
            Priority = melon.Priority,
            AutoPatch = !melon.MelonAssembly.HarmonyDontPatchAll,
            Create = () => MelonDriver.CreateAddon(melon),
        };

        // Without an explicit colour the mod gets Kiln's defaults, like a native addon would.
        if (melon.HasOwnColour)
            candidate.Colour = melon.ConsoleColor.ToArgb();
        if (melon.HasOwnAuthorColour)
            candidate.AuthorColour = melon.AuthorConsoleColor.ToArgb();

        Translate(melon, assembly, candidate.Requirements);
        return candidate;
    }

    private static void Translate(MelonBase melon, Assembly assembly, AddonRequirements needs)
    {
        // MelonLoader lets every mod through when it could not identify the game. Kiln would refuse a
        // mod that names a game, so in that situation the game list is simply not passed on.
        bool gameKnown = GameInfo.Name != GameInfo.Unknown && GameInfo.Developer != GameInfo.Unknown;
        if (gameKnown)
            foreach (var game in melon.Games)
                needs.Games.Add(new GameTarget(game.Developer, game.Name));

        foreach (var process in melon.SupportedProcesses)
            needs.Processes.Add(process.EXE_Name);

        foreach (var version in melon.SupportedGameVersions)
            needs.GameVersions.Add(version.Version);

        switch (melon.SupportedDomain?.Domain)
        {
            case MelonPlatformDomainAttribute.CompatibleDomains.MONO:
                needs.Backend = ScriptingBackend.Mono;
                break;
            case MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP:
                needs.Backend = ScriptingBackend.Il2Cpp;
                break;
        }

        foreach (var os in OperatingSystems(melon.SupportedPlatforms))
            if (!needs.OperatingSystems.Contains(os))
                needs.OperatingSystems.Add(os);

        var conflicts = melon.MelonAssembly.Single<MelonIncompatibleAssembliesAttribute>();
        if (conflicts?.AssemblyNames != null)
            needs.Conflicts.AddRange(conflicts.AssemblyNames);

        // Everything below only shapes the load order. MelonLoader warns about a missing dependency
        // and loads the mod regardless, so none of these may become one of Kiln's hard dependencies,
        // which would make Kiln skip the mod.
        foreach (var reference in assembly.GetReferencedAssemblies())
            AddOrdering(needs, reference.Name);

        AddOrdering(needs, melon.MelonAssembly.Single<MelonAdditionalDependenciesAttribute>()?.AssemblyNames);
        AddOrdering(needs, melon.OptionalDependencies?.AssemblyNames);
    }

    private static void AddOrdering(AddonRequirements needs, params string[] names)
    {
        if (names == null)
            return;

        foreach (var name in names)
            if (!string.IsNullOrEmpty(name) && !needs.OptionalDependencies.Contains(name))
                needs.OptionalDependencies.Add(name);
    }

    private static List<HostOs> OperatingSystems(MelonPlatformAttribute platforms)
    {
        var result = new List<HostOs>();
        if (platforms?.Platforms == null)
            return result;

        foreach (var platform in platforms.Platforms)
        {
            switch (platform)
            {
                case MelonPlatformAttribute.CompatiblePlatforms.UNIVERSAL:
                    return new List<HostOs>();
                case MelonPlatformAttribute.CompatiblePlatforms.WINDOWS_X86:
                case MelonPlatformAttribute.CompatiblePlatforms.WINDOWS_X64:
                    result.Add(HostOs.Windows);
                    break;
                case MelonPlatformAttribute.CompatiblePlatforms.LINUX:
                    result.Add(HostOs.Linux);
                    break;
                case MelonPlatformAttribute.CompatiblePlatforms.MAC:
                    result.Add(HostOs.MacOS);
                    break;
            }
        }

        return result;
    }

    /// <summary>
    /// A reason to refuse the melon that cannot be written as an <see cref="AddonRequirements"/>, or null.
    /// </summary>
    private static string RefusalKilnCannotExpress(MelonBase melon)
    {
        var loader = melon.SupportedMLVersion;
        if (loader != null && !loader.IsCompatible(CompatInfo.ApiVersion))
            return "it asks for MelonLoader " + loader.SemVer + (loader.IsMinimum ? " or newer" : " exactly")
                + ", and Kiln's compatibility layer reproduces MelonLoader " + CompatInfo.ApiVersionText;

        var build = melon.SupportedMLBuild;
        if (build != null && !build.IsCompatible(MelonUtils.HashCode))
            return "it is pinned to one exact MelonLoader build, which Kiln can never be";

        // Kiln's requirement is the operating system alone. A list that names an operating system but
        // not this process's bitness, or only systems Kiln does not run on, is settled here.
        var platforms = melon.SupportedPlatforms;
        if (platforms != null && !platforms.IsCompatible(MelonPlatformAttribute.CompatiblePlatforms.UNIVERSAL)
            && !platforms.IsCompatible(MelonUtils.CurrentPlatform) && OperatingSystems(platforms).Contains(Platform.Os))
            return "it does not support " + (Platform.Is64Bit ? "64-bit" : "32-bit") + " games";

        if (platforms?.Platforms != null && platforms.Platforms.Length > 0
            && !platforms.IsCompatible(MelonPlatformAttribute.CompatiblePlatforms.UNIVERSAL)
            && OperatingSystems(platforms).Count == 0)
            return "it only supports platforms Kiln does not run on";

        return null;
    }
}
