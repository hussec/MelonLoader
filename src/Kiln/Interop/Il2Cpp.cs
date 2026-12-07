#if NET6_0_OR_GREATER
using System;
using System.Reflection;
using Il2CppInterop.Common;
using Il2CppInterop.Common.Attributes;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.Runtime;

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
    public static bool IsIl2CppType(Type type) => type != null && type.IsSubclassOf(typeof(Il2CppObjectBase));

    /// <summary>True for managed classes that were injected into the Il2Cpp runtime.</summary>
    public static bool IsInjectedType(Type type)
    {
        var pointer = GetClassPointer(type);
        return pointer != IntPtr.Zero && RuntimeSpecificsStore.IsInjected(pointer);
    }

    /// <summary>True for types from the generated interop assemblies (the game's own types).</summary>
    public static bool IsGeneratedType(Type type) => IsIl2CppType(type) && !IsInjectedType(type);

    /// <summary>The native Il2CppClass pointer behind <paramref name="type"/>, or zero.</summary>
    public static IntPtr GetClassPointer(Type type)
        => type == null ? IntPtr.Zero : Il2CppClassPointerStore.GetNativeClassPointer(type);

    /// <summary>The generated static field that holds the native MethodInfo pointer for <paramref name="method"/>.</summary>
    public static FieldInfo GetMethodInfoField(MethodBase method)
        => method == null ? null : Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method);

    /// <summary>The native MethodInfo pointer for <paramref name="method"/>, or zero.</summary>
    public static IntPtr GetMethodInfoPointer(MethodBase method)
        => GetMethodInfoField(method)?.GetValue(null) is IntPtr pointer ? pointer : IntPtr.Zero;

    /// <summary>How many callers the generator recorded for <paramref name="method"/>, when known.</summary>
    public static int? GetCallerCount(MethodBase method)
        => method?.GetCustomAttribute<CallerCountAttribute>()?.Count;

    /// <summary>Registers a managed class with the Il2Cpp runtime. Safe to call before the runtime is up: it is deferred.</summary>
    public static void RegisterType(Type type, params Type[] interfaces)
    {
        if (type == null)
            throw new ArgumentNullException(nameof(type));

        TypeRegistration.Request(type, interfaces);
    }

    public static void RegisterType<T>() where T : class => RegisterType(typeof(T));

    /// <summary>Duplicates a native MethodInfo structure, for hooks that need a private copy.</summary>
    public static unsafe IntPtr CopyMethodInfo(IntPtr methodInfo)
    {
        if (methodInfo == IntPtr.Zero)
            return IntPtr.Zero;

        // The structure's size depends on the engine version; the interop runtime knows it.
        var copy = UnityVersionHandler.NewMethod().Pointer;
        var size = UnityVersionHandler.MethodSize();
        Buffer.MemoryCopy((void*)methodInfo, (void*)copy, size, size);
        return copy;
    }

    /// <summary>Wraps a native object pointer in its generated managed type.</summary>
    public static T Wrap<T>(IntPtr pointer)
    {
        if (!IsIl2CppType(typeof(T)))
            throw new ArgumentException(typeof(T).FullName + " is not an Il2Cpp type.", nameof(T));

        return pointer == IntPtr.Zero ? default : Il2CppObjectPool.Get<T>(pointer);
    }
}
#endif
