using System;
using System.Collections.Generic;
using System.Reflection;
using Semver;

namespace Kiln.Modding.Formats;

/// <summary>Kiln's native format: assembly-level <see cref="AddonAttribute"/>s and their companions.</summary>
internal sealed class KilnFormat : IAddonFormat
{
    public string Name => KilnInfo.Name;

    public IEnumerable<AddonCandidate> Describe(Assembly assembly)
    {
        var declarations = (AddonAttribute[])assembly.GetCustomAttributes(typeof(AddonAttribute), false);
        if (declarations.Length == 0)
            yield break;

        foreach (var declaration in declarations)
        {
            var type = declaration.Type;
            if (type == null)
                throw new InvalidOperationException("An [Addon] attribute in " + assembly.GetName().Name + " has no type.");

            AddonKind kind;
            if (typeof(KilnMod).IsAssignableFrom(type))
                kind = AddonKind.Mod;
            else if (typeof(KilnPlugin).IsAssignableFrom(type))
                kind = AddonKind.Plugin;
            else
                throw new InvalidOperationException(type.FullName + " is declared as an addon but derives from neither KilnMod nor KilnPlugin.");

            if (type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null)
                throw new InvalidOperationException(type.FullName + " needs to be a concrete class with a public parameterless constructor.");

            var candidate = new AddonCandidate
            {
                Kind = kind,
                Type = type,
                Info = new AddonInfo(declaration.Name, declaration.Version, declaration.Author, declaration.Link, declaration.Id),
                Create = () => (KilnAddon)Activator.CreateInstance(type),
            };

            ReadCompanions(assembly, candidate);
            yield return candidate;
        }
    }

    private static void ReadCompanions(Assembly assembly, AddonCandidate candidate)
    {
        var needs = candidate.Requirements;

        foreach (ForGameAttribute game in assembly.GetCustomAttributes(typeof(ForGameAttribute), false))
            needs.Games.Add(new GameTarget(game.Developer, game.Name));

        foreach (ForProcessAttribute process in assembly.GetCustomAttributes(typeof(ForProcessAttribute), false))
            if (!string.IsNullOrEmpty(process.ExecutableName))
                needs.Processes.Add(process.ExecutableName);

        foreach (ForGameVersionAttribute version in assembly.GetCustomAttributes(typeof(ForGameVersionAttribute), false))
            if (!string.IsNullOrEmpty(version.Version))
                needs.GameVersions.Add(version.Version);

        var os = Single<ForOsAttribute>(assembly);
        if (os != null)
            needs.OperatingSystems.AddRange(os.OperatingSystems);

        var backend = Single<ForBackendAttribute>(assembly);
        if (backend != null)
            needs.Backend = backend.Backend;

        var minimum = Single<RequiresKilnAttribute>(assembly);
        if (minimum != null)
        {
            if (!SemVersion.TryParse(minimum.MinimumVersion, out var parsed))
                throw new InvalidOperationException("[RequiresKiln(\"" + minimum.MinimumVersion + "\")] is not a valid version.");
            needs.MinimumLoader = parsed;
        }

        var required = Single<DependsOnAttribute>(assembly);
        if (required != null)
            needs.Dependencies.AddRange(required.AssemblyNames);

        var optional = Single<OptionalDependencyAttribute>(assembly);
        if (optional != null)
            needs.OptionalDependencies.AddRange(optional.AssemblyNames);

        var conflicts = Single<ConflictsWithAttribute>(assembly);
        if (conflicts != null)
            needs.Conflicts.AddRange(conflicts.AssemblyNames);

        var priority = Single<LoadPriorityAttribute>(assembly);
        if (priority != null)
            candidate.Priority = priority.Priority;

        var colour = Single<AddonColourAttribute>(assembly);
        if (colour != null)
        {
            candidate.Colour = colour.NameColour;
            candidate.AuthorColour = colour.AuthorColour;
        }

        candidate.AutoPatch = Single<ManualPatchingAttribute>(assembly) == null;
    }

    private static T Single<T>(Assembly assembly) where T : Attribute
    {
        var found = assembly.GetCustomAttributes(typeof(T), false);
        return found.Length == 0 ? null : (T)found[0];
    }
}
