#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.Runtime;
using Il2CppInterop.Runtime.Runtime.VersionSpecific.Class;
using Il2CppInterop.Runtime.Runtime.VersionSpecific.MethodInfo;

namespace Kiln.Runtime;

/// <summary>
/// Corrections to Il2CppInterop's class injector, the part that makes a managed class known to the
/// game's runtime. Three things go wrong in the pinned release when names in the interop assemblies
/// carry the generator's "Il2Cpp" prefix, or when an injected class has pointer parameters:
/// <list type="bullet">
/// <item>Working out which inherited abstract methods a class still has to implement compares type
/// names exactly, so a prefixed name never matches its unprefixed twin and already-implemented
/// methods are treated as missing.</item>
/// <item>Pointer parameters are neither recognised as supported nor described to the game as
/// by-reference, although that is how they travel.</item>
/// <item>Translating a pointer type to its interop equivalent looks for an "Il2CppSystem" type of the
/// same name, finds none, and throws.</item>
/// </list>
/// </summary>
internal static unsafe class InteropClassInjectorFixes
{
    private const string Prefix = "Il2Cpp";

    private delegate string TypeNameReader(Il2CppTypeStruct* type);

    private static readonly MethodInfo IsByRefGetter = Lookup.Getter(typeof(Type), nameof(Type.IsByRef));
    private static readonly MethodInfo TravelsByAddressMethod = Lookup.Method(typeof(InteropClassInjectorFixes), nameof(TravelsByAddress));
    private static readonly MethodInfo CollectAbstractMethodsMethod = Lookup.Method(typeof(InteropClassInjectorFixes), nameof(CollectAbstractMethods));

    private static TypeNameReader _typeName;

    internal static void Install()
    {
        var injector = typeof(ClassInjector);
        var self = typeof(InteropClassInjectorFixes);
        var harmony = Loader.Harmony;

        _typeName = (TypeNameReader)Delegate.CreateDelegate(
            typeof(TypeNameReader), Lookup.Method(injector, "GetIl2CppTypeFullName"));

        harmony.Patch(
            Lookup.Method(injector, nameof(ClassInjector.RegisterTypeInIl2Cpp), typeof(Type), typeof(RegisterTypeOptions)),
            transpiler: Lookup.Patch(self, nameof(UseOwnAbstractMethodSearch)));
        harmony.Patch(
            Lookup.Method(injector, "IsTypeSupported"),
            transpiler: Lookup.Patch(self, nameof(TreatPointersAsByRef)));
        harmony.Patch(
            Lookup.Method(injector, "ConvertMethodInfo"),
            transpiler: Lookup.Patch(self, nameof(TreatPointersAsByRef)));
        harmony.Patch(
            Lookup.Method(injector, "RewriteType"),
            prefix: Lookup.Patch(self, nameof(KeepPointerTypes)));
    }

    private static bool TravelsByAddress(Type type)
        => type != null && (type.IsByRef || type.IsPointer);

    /// <summary>Swaps the first <c>Type.IsByRef</c> test in the method for <see cref="TravelsByAddress"/>.</summary>
    private static IEnumerable<CodeInstruction> TreatPointersAsByRef(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var done = false;
        foreach (var instruction in instructions)
        {
            if (!done && instruction.Calls(IsByRefGetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = TravelsByAddressMethod;
                done = true;
            }
            yield return instruction;
        }

        if (!done)
            throw new MissingMemberException("ClassInjector." + original.Name + " no longer tests Type.IsByRef.");
    }

    /// <summary>
    /// The search is a local function inside the injector, so it has a compiler-made name; its call
    /// site is recognised by the readable part of it.
    /// </summary>
    private static IEnumerable<CodeInstruction> UseOwnAbstractMethodSearch(IEnumerable<CodeInstruction> instructions)
    {
        var done = false;
        foreach (var instruction in instructions)
        {
            if (!done
                && instruction.opcode == OpCodes.Call
                && instruction.operand is MethodInfo called
                && called.Name.Contains("FindAbstractMethods"))
            {
                instruction.operand = CollectAbstractMethodsMethod;
                done = true;
            }
            yield return instruction;
        }

        if (!done)
            throw new MissingMemberException("ClassInjector.RegisterTypeInIl2Cpp no longer calls FindAbstractMethods.");
    }

    private static bool KeepPointerTypes(Type __0, ref Type __result)
    {
        if (__0 == null || !__0.IsPointer)
            return true;

        __result = __0;
        return false;
    }

    /// <summary>
    /// Walks the hierarchy from the root down, adding each abstract method and taking it out again
    /// when a class further down supplies a body for it. What is left is what the injected class
    /// must provide.
    /// </summary>
    private static void CollectAbstractMethods(List<INativeMethodInfoStruct> pending, INativeClassStruct type)
    {
        if (type.Parent != null)
            CollectAbstractMethods(pending, UnityVersionHandler.Wrap(type.Parent));

        for (var index = 0; index < type.MethodCount; index++)
        {
            var method = UnityVersionHandler.Wrap(type.Methods[index]);
            if (method.Flags.HasFlag(Il2CppMethodFlags.METHOD_ATTRIBUTE_ABSTRACT))
            {
                pending.Add(method);
                continue;
            }

            // The nearest ancestor's declaration is the one a body answers.
            var implemented = pending.FindLastIndex(candidate => Implements(method, candidate));
            if (implemented >= 0)
                pending.RemoveAt(implemented);
        }
    }

    private static bool Implements(INativeMethodInfoStruct body, INativeMethodInfoStruct declaration)
    {
        if (declaration.ParametersCount != body.ParametersCount)
            return false;
        if (Marshal.PtrToStringUTF8(declaration.Name) != Marshal.PtrToStringUTF8(body.Name))
            return false;

        for (var index = 0; index < declaration.ParametersCount; index++)
        {
            var ours = IL2CPP.il2cpp_method_get_param_name(body.Pointer, (uint)index);
            var theirs = IL2CPP.il2cpp_method_get_param_name(declaration.Pointer, (uint)index);
            if (Marshal.PtrToStringUTF8(ours) != Marshal.PtrToStringUTF8(theirs))
                return false;

            var ourType = _typeName(UnityVersionHandler.Wrap(body.Parameters, index).ParameterType);
            var theirType = _typeName(UnityVersionHandler.Wrap(declaration.Parameters, index).ParameterType);
            if (!IsSameTypeName(ourType, theirType))
                return false;
        }

        return true;
    }

    /// <summary>Two names are the same type when they match outright or differ only by the interop prefix.</summary>
    private static bool IsSameTypeName(string left, string right)
        => left == right || IsPrefixed(left, right) || IsPrefixed(right, left);

    private static bool IsPrefixed(string candidate, string plain)
        => candidate == Prefix + plain || candidate == Prefix + "." + plain;
}
#endif
