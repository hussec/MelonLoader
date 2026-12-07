using System;
using System.Reflection;
using MonoMod.RuntimeDetour;

namespace Kiln.Runtime;

/// <summary>
/// Refuses detours whose replacement is an instance method. MonoMod will happily install one, but the
/// replacement is then entered without the object it expects, and the result is a corrupted stack and a
/// crash at some later, unrelated moment. An exception at the point of the mistake is far kinder.
/// </summary>
internal static class InstancePatchGuard
{
    internal static void Install()
    {
        Hook.OnDetour += (hook, from, to, target) => RequireStatic(to);
        Detour.OnDetour += (detour, from, to) => RequireStatic(to);
    }

    private static bool RequireStatic(MethodBase replacement)
    {
        if (replacement != null && !replacement.IsStatic)
            throw new ArgumentException("A patch method must be static, but "
                + replacement.DeclaringType?.FullName + "." + replacement.Name + " is an instance method.");

        // True lets MonoMod carry on with the detour.
        return true;
    }
}
