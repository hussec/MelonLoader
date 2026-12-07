using System;
using System.Reflection;
using HarmonyLib;
using MonoMod.RuntimeDetour;

namespace MelonLoader;

/// <summary>
/// Asks that a method, a type or a whole assembly be left alone by Harmony patches and MonoMod
/// detours made by anyone.
/// </summary>
/// <remarks>
/// The shield is enforced by this compatibility layer, so it holds for anything patched through the
/// Harmony and MonoMod that Kiln ships, Kiln addons included.
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Struct)]
public class PatchShield : Attribute
{
    private static bool _installed;
    private static FieldInfo _processorTarget;

    /// <summary>True when nothing shields <paramref name="method"/>, i.e. patching may go ahead.</summary>
    private static bool MayPatch(MethodBase method)
    {
        if (method == null)
            return false;

        Type owner = method.DeclaringType;
        return !method.IsDefined(typeof(PatchShield), false)
            && (owner == null
                || (!owner.IsDefined(typeof(PatchShield), false)
                    && !owner.Assembly.IsDefined(typeof(PatchShield), false)));
    }

    /// <summary>
    /// Puts the checks in place: prefixes on Harmony's own patch, unpatch and reverse-patch entry
    /// points, and vetoes on MonoMod's detour events. A part that cannot be installed is reported and
    /// the rest still goes in.
    /// </summary>
    internal static void Install()
    {
        if (_installed)
            return;
        _installed = true;

        var harmony = new HarmonyLib.Harmony("Kiln.MelonCompat.PatchShield");
        _processorTarget = AccessTools.Field(typeof(PatchProcessor), "original");

        Attempt("reverse patches", () =>
        {
            MethodBase reversePatch = AccessTools.Method("HarmonyLib.PatchFunctions:ReversePatch");
            if (reversePatch != null)
                harmony.Patch(reversePatch, new HarmonyMethod(typeof(PatchShield), nameof(BeforeReversePatch)));
        });

        Attempt("patches", () =>
        {
            var guard = new HarmonyMethod(typeof(PatchShield), nameof(BeforeProcessorCall));
            foreach (MethodInfo method in typeof(PatchProcessor).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                if (method.Name == "Patch" || method.Name == "Unpatch")
                    harmony.Patch(method, guard);
        });

        Attempt("detours", () =>
        {
            Hook.OnDetour += (detour, original, replacement, target) => MayPatch(original);
            ILHook.OnDetour += (detour, original, manipulator) => MayPatch(original);
            Detour.OnDetour += (detour, original, replacement) => MayPatch(original);
        });
    }

    private static void Attempt(string what, Action install)
    {
        try
        {
            install();
        }
        catch (Exception failure)
        {
            MelonLogger.Warning("PatchShield cannot guard against " + what + ": " + failure.Message);
        }
    }

    // Harmony prefixes: returning false skips the call they guard.

    private static bool BeforeReversePatch(MethodBase __1) => MayPatch(__1);

    private static bool BeforeProcessorCall(PatchProcessor __instance)
        => MayPatch(_processorTarget?.GetValue(__instance) as MethodBase);
}
