using Kiln.Events;
using Kiln.Modding;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>
/// Starts a melon that did not come through Kiln's folder scan: one made with
/// <see cref="MelonBase.CreateWrapper{T}"/>, or found by <see cref="MelonAssembly.LoadMelons"/> in an
/// assembly a mod loaded by hand.
/// </summary>
/// <remarks>
/// Kiln's public loader only accepts a file path. To give such a melon the same life as any other
/// addon, this repeats the handful of steps <c>AddonLoader</c> performs after it has described a file,
/// using the core's internal entry points. It is the one place this layer reaches that far into Kiln.
/// </remarks>
internal static class ManualActivation
{
    internal static bool Register(MelonBase melon)
    {
        if (melon.Info == null || melon.MelonAssembly == null)
        {
            MelonLogger.Error("Failed to register a " + melon.MelonTypeName + ": it has no MelonInfo. Create it with MelonBase.CreateWrapper or declare it with [MelonInfo].");
            return false;
        }

        if (MelonBase.FindMelon(melon.Info.Name, melon.Info.Author) != null)
        {
            MelonLogger.Warning("Failed to register " + melon.MelonTypeName + " '" + melon.Info.Name + "': a melon with the same name and author is already registered.");
            return false;
        }

        // Nothing has checked this melon yet, so the full MelonLoader-style check applies.
        var problems = melon.FindIncompatiblitiesFromContext();
        if (problems.Length != 0)
        {
            MelonBase.PrintIncompatibilities(problems, melon);
            return false;
        }

        var candidate = MelonFormat.Describe(melon);
        var assembly = melon.MelonAssembly.Assembly;

        bool firstFromAssembly = AddonRegistry.FindAssembly(assembly) == null;
        var source = AddonRegistry.Track(assembly, melon.MelonAssembly.Location);
        if (firstFromAssembly)
            KilnEvents.AddonAssemblyLoaded.Raise(source);

        var addon = candidate.Create();
        addon.Bind(candidate, source);
        AddonRegistry.Add(addon);

        if (!addon.Load())
        {
            AddonRegistry.Remove(addon);
            return false;
        }

        KilnEvents.AddonRegistered.Raise(addon);

        // Before start-up has finished, Kiln patches and readies everything in its registry itself.
        if (KilnEvents.Started.HasFired)
        {
            addon.ApplyPatches();
            addon.Ready();
        }

        return true;
    }
}
