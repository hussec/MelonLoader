#if NET6_0_OR_GREATER
using System;
using System.Reflection;

namespace Kiln.Interop;

/// <summary>
/// Put on a class deriving from an Il2Cpp type (a MonoBehaviour, say) and Kiln registers it with the
/// game's runtime when the addon loads, so the engine can instantiate it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RegisterInIl2CppAttribute : Attribute
{
    /// <summary>Il2Cpp interfaces the class implements, if any.</summary>
    public Type[] Interfaces { get; }

    public RegisterInIl2CppAttribute(params Type[] interfaces) => Interfaces = interfaces ?? Type.EmptyTypes;
}

/// <summary>Helpers for working with the game's Il2Cpp types from managed code.</summary>
public static class Il2Cpp
{
    /// <summary>True for any type that wraps an Il2Cpp object, generated or injected.</summary>
    public static bool IsIl2CppType(Type type) => throw new NotImplementedException();

    /// <summary>True for managed classes that were injected into the Il2Cpp runtime.</summary>
    public static bool IsInjectedType(Type type) => throw new NotImplementedException();

    /// <summary>True for types from the generated interop assemblies (the game's own types).</summary>
    public static bool IsGeneratedType(Type type) => IsIl2CppType(type) && !IsInjectedType(type);

    /// <summary>The native Il2CppClass pointer behind <paramref name="type"/>, or zero.</summary>
    public static IntPtr GetClassPointer(Type type) => throw new NotImplementedException();

    /// <summary>The generated static field that holds the native MethodInfo pointer for <paramref name="method"/>.</summary>
    public static FieldInfo GetMethodInfoField(MethodBase method) => throw new NotImplementedException();

    /// <summary>The native MethodInfo pointer for <paramref name="method"/>, or zero.</summary>
    public static IntPtr GetMethodInfoPointer(MethodBase method) => throw new NotImplementedException();

    /// <summary>How many callers the generator recorded for <paramref name="method"/>, when known.</summary>
    public static int? GetCallerCount(MethodBase method) => throw new NotImplementedException();

    /// <summary>Registers a managed class with the Il2Cpp runtime. Safe to call before the runtime is up: it is deferred.</summary>
    public static void RegisterType(Type type, params Type[] interfaces) => throw new NotImplementedException();

    public static void RegisterType<T>() where T : class => RegisterType(typeof(T));

    /// <summary>Duplicates a native MethodInfo structure, for hooks that need a private copy.</summary>
    public static IntPtr CopyMethodInfo(IntPtr methodInfo) => throw new NotImplementedException();

    /// <summary>Wraps a native object pointer in its generated managed type.</summary>
    public static T Wrap<T>(IntPtr pointer) => throw new NotImplementedException();
}
#endif
