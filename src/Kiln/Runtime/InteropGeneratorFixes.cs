#if NET6_0_OR_GREATER
using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using AsmResolver.DotNet;
using Il2CppInterop.Generator.Contexts;
using Il2CppInterop.Generator.Extensions;

namespace Kiln.Runtime;

/// <summary>
/// Corrections to the Il2CppInterop generator, which writes the interop assemblies on first launch.
/// <list type="bullet">
/// <item>It finds the rewritten counterpart of an assembly by object identity. A type reached through
/// a reference resolves to a different object for the same assembly, the lookup misses, and
/// generation dies with a key-not-found error on a good share of games. Here the lookup goes by name
/// instead, with or without the "Il2Cpp" prefix the generator puts on names that would clash.</item>
/// <item>Where a method parameter is typed as a generic parameter, generated code hands over a boxed
/// game struct as the box itself, although the game expects the value inside it: unboxing is switched
/// off for that one case. It is switched back on, to match every other kind of struct argument.</item>
/// </list>
/// </summary>
internal static class InteropGeneratorFixes
{
    private const string Prefix = "Il2Cpp";

    // Keyed weakly: a generator run and everything remembered about it go away together.
    private static readonly ConditionalWeakTable<RewriteGlobalContext, ConcurrentDictionary<string, AssemblyRewriteContext>> Known = new();

    internal static void Install()
    {
        var context = typeof(RewriteGlobalContext);
        var self = typeof(InteropGeneratorFixes);
        var harmony = Loader.Harmony;

        harmony.Patch(
            Lookup.Method(context, "AddAssemblyContext"),
            postfix: Lookup.Patch(self, nameof(Remember)));
        harmony.Patch(
            Lookup.Method(context, nameof(RewriteGlobalContext.GetNewAssemblyForOriginal)),
            prefix: Lookup.Patch(self, nameof(FindAssemblyByName)));
        harmony.Patch(
            Lookup.Method(context, nameof(RewriteGlobalContext.TryGetNewTypeForOriginal)),
            prefix: Lookup.Patch(self, nameof(FindTypeByAssemblyName)));
        harmony.Patch(
            Lookup.Method(typeof(ILGeneratorEx), nameof(ILGeneratorEx.EmitObjectToPointer)),
            prefix: Lookup.Patch(self, nameof(UnboxGenericStructsToo)));
    }

    private static void Remember(RewriteGlobalContext __instance, AssemblyRewriteContext context)
    {
        string name = context?.OriginalAssembly?.Name;
        if (!string.IsNullOrEmpty(name))
            Known.GetOrCreateValue(__instance)[name] = context;
    }

    private static bool FindAssemblyByName(RewriteGlobalContext __instance, AssemblyDefinition oldAssembly, ref AssemblyRewriteContext __result)
    {
        var found = Find(__instance, oldAssembly);
        if (found == null)
            return true;

        __result = found;
        return false;
    }

    private static bool FindTypeByAssemblyName(RewriteGlobalContext __instance, TypeDefinition originalType, ref TypeRewriteContext __result)
    {
        var found = Find(__instance, originalType?.DeclaringModule?.Assembly);
        if (found == null)
            return true;

        __result = found.TryGetContextForOriginalType(originalType);
        return false;
    }

    private static void UnboxGenericStructsToo(bool unboxNonBlittableType, ref bool unboxNonBlittableGeneric)
        => unboxNonBlittableGeneric = unboxNonBlittableType;

    private static AssemblyRewriteContext Find(RewriteGlobalContext owner, AssemblyDefinition original)
    {
        string name = original?.Name;
        if (string.IsNullOrEmpty(name) || !Known.TryGetValue(owner, out var byName))
            return null;

        if (byName.TryGetValue(name, out var exact))
            return exact;

        var twin = name.StartsWith(Prefix, StringComparison.Ordinal) ? name.Substring(Prefix.Length) : Prefix + name;
        return byName.TryGetValue(twin, out var other) ? other : null;
    }
}
#endif
