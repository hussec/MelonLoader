#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using HarmonyLib;
using Il2CppInterop.HarmonySupport;
using Kiln.Logging;
using Kiln.Native;
using MonoMod.Utils;
using Code = Mono.Cecil.Cil.Code;
using MethodReference = Mono.Cecil.MethodReference;

namespace Kiln.Runtime;

/// <summary>
/// Supplies engine functions the game's build left out.
///
/// Unity implements much of its API as "internal calls": native functions the scripting runtime
/// looks up by name. A game build only keeps the ones the game itself uses, so a mod calling
/// anything else gets a null function. The interop assemblies, on the other hand, are generated from
/// complete engine libraries and often hold a managed body for the missing function. When a lookup
/// comes back empty, this finds such a body, wraps it so native code can call it, and registers the
/// wrapper under the requested name.
/// </summary>
internal static class ICallInjector
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr ResolveFn(IntPtr name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RegisterFn(IntPtr name, IntPtr function);

    private const string Prefix = "Il2Cpp";

    private static readonly object Sync = new();
    private static readonly Dictionary<string, IntPtr> Resolved = new();

    // The game holds bare pointers to these, so they must stay reachable for good.
    private static readonly List<object> KeptAlive = new();

    private static NativeHook<ResolveFn> _resolveHook;
    private static RegisterFn _register;
    private static Type _patcherType;
    private static MethodInfo _makeTrampoline;

    internal static void Install()
    {
        _patcherType = Lookup.Type(typeof(HarmonySupport).Assembly, "Il2CppInterop.HarmonySupport.Il2CppDetourMethodPatcher");
        _makeTrampoline = Lookup.Method(_patcherType, "GenerateNativeToManagedTrampoline");

        var game = NativeModule.Load(Paths.GameAssemblyLibrary);
        _register = game.GetFunction<RegisterFn>("il2cpp_add_internal_call");

        _resolveHook = new NativeHook<ResolveFn>(game.GetExport("il2cpp_resolve_icall"), OnResolve);
        _resolveHook.Attach();
    }

    internal static void Shutdown()
    {
        _resolveHook?.Detach();
        _resolveHook = null;
    }

    private static IntPtr OnResolve(IntPtr name)
    {
        // This is called by the game on its own threads; an exception has nowhere to go from here.
        try
        {
            return Resolve(name);
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Could not stand in for an internal call: " + failure);
            return IntPtr.Zero;
        }
    }

    private static IntPtr Resolve(IntPtr name)
    {
        var hook = _resolveHook;
        if (hook == null)
            return IntPtr.Zero;

        var requested = Marshal.PtrToStringAnsi(name);
        if (string.IsNullOrEmpty(requested))
            return hook.Original(name);

        lock (Sync)
        {
            if (Resolved.TryGetValue(requested, out var known))
                return known;

            var function = hook.Original(name);
            if (function == IntPtr.Zero)
            {
                // A stand-in is built from interop types and calls back into the game through the
                // interop runtime, so there is nothing to offer until that is up. Asked again
                // later, the same name gets a proper answer.
                if (!Interop.Il2CppRuntime.IsRunning)
                    return IntPtr.Zero;

                var standIn = FindStandIn(requested);
                if (standIn == null)
                    return IntPtr.Zero;

                function = MakeCallable(standIn);
                _register(name, function);
                Log.Core.Info("Supplied missing internal call " + requested + " from " + standIn.DeclaringType.Assembly.GetName().Name);
            }

            Resolved[requested] = function;
            return function;
        }
    }

    /// <summary>
    /// Looks for a managed method that can do the job of the internal call named
    /// <c>Namespace.Type::Method</c> or <c>Namespace.Type::Method(ParameterTypes)</c>.
    /// </summary>
    private static MethodInfo FindStandIn(string requested)
    {
        var separator = requested.IndexOf("::", StringComparison.Ordinal);
        if (separator <= 0)
            return null;

        var wanted = requested.Substring(separator + 2);
        if (wanted.EndsWith("()", StringComparison.Ordinal))
            wanted = wanted.Substring(0, wanted.Length - 2);

        var type = FindType(requested.Substring(0, separator));
        if (type == null)
            return null;

        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        foreach (var method in type.GetMethods(all))
        {
            try
            {
                if ((method.Name == wanted || Describe(method) == wanted) && IsUsable(method))
                    return method;
            }
            catch (Exception)
            {
                // Methods that cannot even be inspected are no use as stand-ins; try the next one.
            }
        }

        return null;
    }

    private static bool IsUsable(MethodInfo method)
    {
        // An internal call has one fixed native signature.
        if (method.IsGenericMethod || method.IsAbstract)
            return false;

        // Anything that is itself implemented natively would only lead straight back here.
        const MethodImplAttributes native =
            MethodImplAttributes.InternalCall | MethodImplAttributes.Native | MethodImplAttributes.Unmanaged;
        if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0
            || (method.GetMethodImplementationFlags() & native) != 0
            || method.GetMethodBody() == null)
            return false;

        using var copy = new DynamicMethodDefinition(method);
        var body = copy.Definition.Body.Instructions;

        // Where the generator had no real body to offer it writes one that only throws.
        if (body.Count == 2 && body[1].OpCode.Code == Code.Throw)
            return false;

        foreach (var instruction in body)
        {
            // Bodies that pin a ReadOnlySpan fail at run time with a missing-method error.
            if ((instruction.OpCode.Code == Code.Call || instruction.OpCode.Code == Code.Callvirt)
                && instruction.Operand is MethodReference callee
                && callee.Name.Contains("GetPinnableReference")
                && callee.DeclaringType.Name.Contains("ReadOnlySpan"))
                return false;
        }

        return true;
    }

    private static Type FindType(string fullName)
    {
        // Interop assemblies name a type either as the game does or with the prefix, as a namespace
        // root or run straight into the name, depending on whether it would clash with a .NET type.
        var candidates = new[] { Prefix + "." + fullName, Prefix + fullName, fullName };

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var candidate in candidates)
            {
                Type found;
                try
                {
                    found = assembly.GetType(candidate, false);
                }
                catch (Exception)
                {
                    continue;
                }

                if (found != null)
                    return found;
            }
        }

        return null;
    }

    /// <summary>Writes a method the way internal call names do: <c>Name(Type1,Type2)</c>, with game type names.</summary>
    private static string Describe(MethodBase method)
    {
        var parameters = method.GetParameters();
        if (parameters.Length == 0)
            return method.Name;

        var text = new StringBuilder(method.Name).Append('(');
        for (var index = 0; index < parameters.Length; index++)
        {
            if (index > 0)
                text.Append(',');
            var type = parameters[index].ParameterType;
            text.Append((type.FullName ?? type.Name)
                .Replace(Prefix + ".", string.Empty)
                .Replace(Prefix, string.Empty));
        }
        return text.Append(')').ToString();
    }

    /// <summary>
    /// Borrows the adapter Il2CppInterop builds for Harmony patches on game methods: a method with the
    /// native signature that converts its arguments, calls the managed one, and converts the result back.
    /// </summary>
    private static IntPtr MakeCallable(MethodInfo standIn)
    {
        var patcher = Activator.CreateInstance(_patcherType, standIn);
        using var definition = (DynamicMethodDefinition)_makeTrampoline.Invoke(patcher, new object[] { standIn });
        var adapter = definition.Generate();

        // Handed to the game as a proper unmanaged entry point, so the runtime knows when a game
        // thread has crossed into managed code.
        var shape = DelegateTypeFactory.instance.CreateDelegateType(adapter, CallingConvention.Cdecl);
        var callable = adapter.CreateDelegate(shape);
        var pointer = Marshal.GetFunctionPointerForDelegate(callable);

        KeptAlive.Add(callable);
        return pointer;
    }
}
#endif
