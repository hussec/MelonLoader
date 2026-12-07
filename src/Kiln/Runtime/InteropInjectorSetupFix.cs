#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Kiln.Game;

namespace Kiln.Runtime;

/// <summary>
/// Adjusts which native hooks Il2CppInterop's injector places when it starts.
///
/// The injector hooks the game's generic-method lookup, and has two variants of that hook because
/// the function's shape changed in Unity 6. It chooses between them on the major version alone, but
/// the new shape was also back-ported to late 2020.3 and 2022.3 patch releases; on those the old
/// variant locates the wrong function and the game crashes. The newer variant is chosen for them here.
///
/// Two further hooks are left out where their targets cannot be located dependably. Each serves one
/// corner of class injection, and losing that corner is better than hooking the wrong function.
/// </summary>
internal static class InteropInjectorSetupFix
{
    private const string OlderLookupHook = "GenericMethodGetMethodHook";
    private const string NewerLookupHook = "GenericMethodGetMethodHook_Unity6";
    private const string ApplyMethod = "ApplyHook";

    private static Type _helpers;

    internal static void Install()
    {
        _helpers = Lookup.Type(typeof(ClassInjector).Assembly, "Il2CppInterop.Runtime.Injection.InjectorHelpers");

        Loader.Harmony.Patch(
            Lookup.Method(_helpers, "Setup"),
            transpiler: Lookup.Patch(typeof(InteropInjectorSetupFix), nameof(ChooseHooks)));
    }

    /// <summary>True for the releases that carry the Unity 6 form of the generic-method lookup.</summary>
    private static bool HasNewerLookup()
    {
        var version = GameInfo.EngineVersion;
        if (version.Major >= 6000)
            return true;
        if (version.Major == 2020 && version.Minor == 3)
            return version.Build >= 48;
        if (version.Major == 2022 && version.Minor == 3)
            return version.Build >= 62;
        return false;
    }

    private static HashSet<string> HooksToLeaveOut(bool newerLookup)
    {
        var names = new HashSet<string>();
#if OSX
        // The macOS player's compiler tends to inline the function this hook looks for. The search
        // then settles on a neighbour that takes different arguments, and hooking that crashes.
        names.Add("GetTypeInfoFromTypeDefinitionIndexHook");
#endif
#if LINUX
        // Found on Linux by walking a chain of calls, which does not lead to the right place on the
        // releases above. Only injected enums need it.
        if (newerLookup)
            names.Add("GetFieldDefaultValueHook");
#endif
        return names;
    }

    /// <summary>
    /// Every hook is placed by the same two instructions: load the static field that holds it, call
    /// its apply method. Each such pair is either kept, pointed at another hook, or blanked out.
    /// </summary>
    private static IEnumerable<CodeInstruction> ChooseHooks(IEnumerable<CodeInstruction> instructions)
    {
        var newerLookup = HasNewerLookup();
        var leaveOut = HooksToLeaveOut(newerLookup);
        var code = new List<CodeInstruction>(instructions);
        var redirected = false;

        for (var index = 0; index + 1 < code.Count; index++)
        {
            var load = code[index];
            var call = code[index + 1];
            if (load.opcode != OpCodes.Ldsfld
                || load.operand is not FieldInfo field
                || field.DeclaringType != _helpers
                || call.operand is not MethodInfo applied
                || applied.Name != ApplyMethod)
                continue;

            if (leaveOut.Remove(field.Name))
            {
                // Blanked rather than removed, so branches that land on the pair still have a target.
                load.opcode = call.opcode = OpCodes.Nop;
                load.operand = call.operand = null;
            }
            else if (newerLookup && field.Name == OlderLookupHook)
            {
                // The two hooks are different closed generic types, so the call has to change with the field.
                var replacement = Lookup.Field(_helpers, NewerLookupHook);
                load.operand = replacement;
                call.operand = AccessTools.Method(replacement.FieldType, ApplyMethod)
                    ?? throw new MissingMemberException(replacement.FieldType.FullName + " has no method " + ApplyMethod + ".");
                redirected = true;
            }
        }

        if (leaveOut.Count != 0)
            throw new MissingMemberException("InjectorHelpers.Setup no longer applies " + string.Join(", ", leaveOut) + ".");
        if (newerLookup && !redirected)
            throw new MissingMemberException("InjectorHelpers.Setup no longer applies " + OlderLookupHook + ".");

        return code;
    }
}
#endif
