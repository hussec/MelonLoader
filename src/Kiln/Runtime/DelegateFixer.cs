#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Text;
#if WINDOWS
using System.Diagnostics;
using Kiln.Logging;
using Kiln.Modding;
using Microsoft.Diagnostics.Runtime;
#endif

namespace Kiln.Runtime;

/// <summary>
/// Makes sure that what is handed to native code as a hook is something native code can call.
///
/// Under Mono, the address of a managed method doubles as a native entry point, and a lot of hooking
/// code was written on that assumption. CoreCLR is stricter. Native code has to come in through a
/// stub that the runtime builds from a delegate, and the delegate's type has to say which calling
/// convention the native side uses; a generic delegate cannot be given such a stub at all. Where a
/// delegate falls short, an equivalent one of a generated, properly annotated type is used instead.
/// </summary>
internal static class DelegateFixer
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, Type> Shapes = new();

    private static ModuleBuilder _module;

    /// <summary>
    /// A native entry point for <paramref name="callback"/>. <paramref name="holder"/> is the delegate
    /// the entry point belongs to - the callback itself or its stand-in - and has to be kept reachable
    /// for as long as native code may call the address.
    /// </summary>
    internal static IntPtr PointerFor(Delegate callback, out Delegate holder)
    {
        holder = callback;
        if (callback == null)
            return IntPtr.Zero;

        if (!IsCallableAsIs(callback))
        {
            try
            {
                var invoke = callback.GetType().GetMethod("Invoke");
                holder = Delegate.CreateDelegate(ShapeFor(invoke), callback.Target, callback.Method);
            }
            catch (Exception)
            {
                // Combined delegates and a few exotic targets cannot be re-bound. Whatever is wrong
                // with the original, the runtime's own error below will describe it best.
                holder = callback;
            }
        }

        return Marshal.GetFunctionPointerForDelegate(holder);
    }

    private static bool IsCallableAsIs(Delegate callback)
    {
        var type = callback.GetType();
        return !type.IsGenericType && type.IsDefined(typeof(UnmanagedFunctionPointerAttribute), false);
    }

    /// <summary>
    /// A delegate type with the given signature, marked as C-callable. One is generated per distinct
    /// signature and then reused.
    /// </summary>
    private static Type ShapeFor(MethodInfo signature)
    {
        var parameters = signature.GetParameters();
        var types = new Type[parameters.Length];
        var key = new StringBuilder(Identify(signature.ReturnParameter));
        for (var index = 0; index < parameters.Length; index++)
        {
            types[index] = parameters[index].ParameterType;
            key.Append('|').Append(Identify(parameters[index]));
        }

        lock (Sync)
        {
            if (Shapes.TryGetValue(key.ToString(), out var known))
                return known;

            _module ??= AssemblyBuilder
                .DefineDynamicAssembly(new AssemblyName("Kiln.NativeCallbacks"), AssemblyBuilderAccess.Run)
                .DefineDynamicModule("Kiln.NativeCallbacks");

            var type = _module.DefineType(
                "NativeCallback" + Shapes.Count,
                TypeAttributes.Public | TypeAttributes.Sealed,
                typeof(MulticastDelegate));
            type.SetCustomAttribute(new CustomAttributeBuilder(
                typeof(UnmanagedFunctionPointerAttribute).GetConstructor(new[] { typeof(CallingConvention) }),
                new object[] { CallingConvention.Cdecl }));

            // A delegate type is nothing but these two members, both implemented by the runtime.
            const MethodAttributes member = MethodAttributes.Public | MethodAttributes.HideBySig;
            type.DefineConstructor(
                    member | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName,
                    CallingConventions.Standard,
                    new[] { typeof(object), typeof(IntPtr) })
                .SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);

            var invoke = type.DefineMethod(
                "Invoke",
                member | MethodAttributes.Virtual | MethodAttributes.NewSlot,
                signature.ReturnType,
                types);
            invoke.SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);

            CopyMarshalling(signature.ReturnParameter, invoke.DefineParameter(0, ParameterAttributes.Retval, null));
            for (var index = 0; index < parameters.Length; index++)
                CopyMarshalling(parameters[index], invoke.DefineParameter(index + 1, parameters[index].Attributes, parameters[index].Name));

            var created = type.CreateType();
            Shapes[key.ToString()] = created;
            return created;
        }
    }

    private static string Identify(ParameterInfo parameter)
    {
        var marshalling = parameter.GetCustomAttribute<MarshalAsAttribute>();
        return parameter.ParameterType.TypeHandle.Value.ToString("x")
            + (parameter.IsOut ? "o" : string.Empty)
            + (marshalling == null ? string.Empty : "m" + (int)marshalling.Value);
    }

    /// <summary>Carries over how a value is to be converted, where the original says (a one-byte bool, for one).</summary>
    private static void CopyMarshalling(ParameterInfo from, ParameterBuilder to)
    {
        var marshalling = from.GetCustomAttribute<MarshalAsAttribute>();
        if (marshalling == null)
            return;

        to.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(MarshalAsAttribute).GetConstructor(new[] { typeof(UnmanagedType) }),
            new object[] { marshalling.Value }));
    }

#if WINDOWS
    private static readonly Dictionary<MethodInfo, Delegate> Repairs = new();

    /// <summary>
    /// Checks a bare address someone wants to redirect a native function to. Returns the address to
    /// use: the same one, or that of a stand-in when the original was the body of a managed method,
    /// which the game cannot call safely. Throws when it is one and no stand-in can be made.
    ///
    /// Telling the two apart means asking the runtime's debugging interface which method, if any, an
    /// address belongs to. That interface needs a snapshot of the process, which only Windows can
    /// take cheaply - hence this check exists only there.
    /// </summary>
    internal static IntPtr Verify(IntPtr detour)
    {
        MethodBase method;
        try
        {
            method = ManagedMethodAt(detour);
        }
        catch (Exception failure)
        {
            // Not being able to look is no reason to refuse a hook that is most likely fine.
            Log.Core.Debug("Could not inspect the hook at 0x" + detour.ToString("X") + ": " + failure.Message);
            return detour;
        }

        if (method == null || method.IsDefined(typeof(UnmanagedCallersOnlyAttribute), false))
            return detour;

        var culprit = AddonOnStack();
        var log = culprit?.Log ?? Log.Core;
        var who = culprit?.Info?.Name ?? "An addon";
        var where = method.DeclaringType?.FullName + "." + method.Name;

        if (method is MethodInfo target && target.IsStatic)
        {
            try
            {
                Delegate repair;
                lock (Sync)
                {
                    if (!Repairs.TryGetValue(target, out repair))
                        Repairs[target] = repair = Delegate.CreateDelegate(ShapeFor(target), target);
                }

                log.Warn(who + " hooked a native function straight to the managed method " + where
                    + ". Kiln has put a proper native entry point in between so the game does not crash,"
                    + " but the hook should be given a delegate marked [UnmanagedFunctionPointer],"
                    + " or a method marked [UnmanagedCallersOnly].");
                return Marshal.GetFunctionPointerForDelegate(repair);
            }
            catch (Exception failure)
            {
                log.Debug("No native entry point could be made for " + where + ": " + failure.Message);
            }
        }

        throw new InvalidOperationException(
            who + " tried to redirect a native function straight to the managed method " + where
            + ". That would crash the game. Pass Marshal.GetFunctionPointerForDelegate of a delegate"
            + " marked [UnmanagedFunctionPointer], or the address of a method marked [UnmanagedCallersOnly].");
    }

    private static MethodBase ManagedMethodAt(IntPtr address)
    {
        using var target = DataTarget.CreateSnapshotAndAttach(Environment.ProcessId);
        if (target.ClrVersions.Length == 0)
            return null;

        using var runtime = target.ClrVersions[0].CreateRuntime();
        var method = runtime.GetMethodByInstructionPointer((ulong)address.ToInt64());
        return method == null ? null : MethodHandles.Resolve((IntPtr)(long)method.MethodDesc);
    }

    private static KilnAddon AddonOnStack()
    {
        foreach (var frame in new StackTrace().GetFrames())
        {
            var assembly = frame.GetMethod()?.DeclaringType?.Assembly;
            var addon = assembly == null ? null : AddonRegistry.FirstIn(assembly);
            if (addon != null)
                return addon;
        }

        return null;
    }
#endif
}
#endif
