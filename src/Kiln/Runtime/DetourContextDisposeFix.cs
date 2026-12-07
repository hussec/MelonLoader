using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MonoMod.RuntimeDetour;

namespace Kiln.Runtime;

/// <summary>
/// Repairs DetourContext.Dispose in the MonoMod release Kiln ships. Its guard is inverted - it returns
/// early unless the context was <em>already</em> disposed - so a disposed context is never taken off
/// the thread's stack, and every detour created afterwards on that thread silently inherits its
/// priority and ordering. Flipping the one branch gives the behaviour the method was meant to have.
/// </summary>
internal static class DetourContextDisposeFix
{
    private static FieldInfo _isDisposed;

    internal static void Install()
    {
        _isDisposed = Lookup.Field(typeof(DetourContext), "IsDisposed");

        Loader.Harmony.Patch(
            Lookup.Method(typeof(DetourContext), nameof(DetourContext.Dispose)),
            transpiler: Lookup.Patch(typeof(DetourContextDisposeFix), nameof(InvertGuard)));
    }

    private static IEnumerable<CodeInstruction> InvertGuard(IEnumerable<CodeInstruction> instructions)
    {
        CodeInstruction previous = null;
        var inverted = false;

        foreach (var instruction in instructions)
        {
            // The guard is the first branch that tests the flag.
            if (!inverted && previous != null && previous.LoadsField(_isDisposed))
            {
                if (instruction.opcode == OpCodes.Brtrue || instruction.opcode == OpCodes.Brtrue_S)
                {
                    instruction.opcode = OpCodes.Brfalse;
                    inverted = true;
                }
                else if (instruction.opcode == OpCodes.Brfalse || instruction.opcode == OpCodes.Brfalse_S)
                {
                    instruction.opcode = OpCodes.Brtrue;
                    inverted = true;
                }
            }

            yield return instruction;
            previous = instruction;
        }

        if (!inverted)
            throw new InvalidOperationException("DetourContext.Dispose no longer starts with the guard this fix inverts.");
    }
}
