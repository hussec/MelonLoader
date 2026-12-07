using System;
using System.Reflection;
using Kiln;
#if NET6_0_OR_GREATER
using Kiln.Interop;
#endif

namespace MelonLoader;

/// <summary>
/// Questions about the game's Il2Cpp types, answered by <c>Kiln.Interop.Il2Cpp</c>.
/// </summary>
/// <remarks>
/// As in MelonLoader, every member throws on a Mono game. The <c>logSuccess</c> arguments have no
/// effect: Kiln reports successful registrations in its debug log only.
/// </remarks>
public static class InteropSupport
{
    /// <summary>
    /// The contract MelonLoader's support module fulfils. Kiln has no support modules, so nothing
    /// implements or consumes this interface here; it exists so that references to it resolve.
    /// </summary>
    public interface Interface
    {
        bool IsInheritedFromIl2CppObjectBase(Type type);
        bool IsInjectedType(Type type);
        IntPtr GetClassPointerForType(Type type);
        FieldInfo MethodBaseToIl2CppFieldInfo(MethodBase method);
        int? GetIl2CppMethodCallerCount(MethodBase method);
        void RegisterTypeInIl2CppDomain(Type type, bool logSuccess);
        void RegisterTypeInIl2CppDomainWithInterfaces(Type type, Type[] interfaces, bool logSuccess);
        IntPtr CopyMethodInfoStruct(IntPtr ptr);
    }

    private static void RequireIl2Cpp()
    {
        if (!Platform.IsIl2Cpp)
            throw new Exception("MelonLoader.InteropSupport can't be used on Non-Il2Cpp Games");
    }

    private static T Required<T>(T value, string what) where T : class
        => value ?? throw new NullReferenceException("The " + what + " cannot be null.");

#if NET6_0_OR_GREATER
    public static bool IsGeneratedAssemblyType(Type type)
        => IsInheritedFromIl2CppObjectBase(type) && !IsInjectedType(type);

    public static bool IsInheritedFromIl2CppObjectBase(Type type)
    {
        RequireIl2Cpp();
        return Il2Cpp.IsIl2CppType(Required(type, "type"));
    }

    public static bool IsInjectedType(Type type)
    {
        RequireIl2Cpp();
        return Il2Cpp.IsInjectedType(Required(type, "type"));
    }

    public static IntPtr GetClassPointerForType(Type type)
    {
        RequireIl2Cpp();
        return Il2Cpp.GetClassPointer(Required(type, "type"));
    }

    public static IntPtr MethodBaseToIl2CppMethodInfoPointer(MethodBase method)
    {
        RequireIl2Cpp();
        return Il2Cpp.GetMethodInfoPointer(Required(method, "method"));
    }

    public static FieldInfo MethodBaseToIl2CppFieldInfo(MethodBase method)
    {
        RequireIl2Cpp();
        return Il2Cpp.GetMethodInfoField(Required(method, "method"));
    }

    public static T Il2CppObjectPtrToIl2CppObject<T>(IntPtr ptr)
    {
        RequireIl2Cpp();
        if (ptr == IntPtr.Zero)
            throw new NullReferenceException("The ptr cannot be IntPtr.Zero.");
        if (!IsGeneratedAssemblyType(typeof(T)))
            throw new NullReferenceException("The type must be a Generated Assembly Type.");
        return Il2Cpp.Wrap<T>(ptr);
    }

    public static int? GetIl2CppMethodCallerCount(MethodBase method)
    {
        RequireIl2Cpp();
        return Il2Cpp.GetCallerCount(Required(method, "method"));
    }

    public static void RegisterTypeInIl2CppDomain(Type type) => RegisterTypeInIl2CppDomain(type, true);

    public static void RegisterTypeInIl2CppDomain(Type type, bool logSuccess)
    {
        RequireIl2Cpp();
        Il2Cpp.RegisterType(Required(type, "type"));
    }

    public static void RegisterTypeInIl2CppDomainWithInterfaces(Type type, Type[] interfaces)
        => RegisterTypeInIl2CppDomainWithInterfaces(type, interfaces, true);

    public static void RegisterTypeInIl2CppDomainWithInterfaces(Type type, Type[] interfaces, bool logSuccess)
    {
        RequireIl2Cpp();
        Required(type, "type");
        if (Required(interfaces, "interfaces").Length == 0)
            throw new NullReferenceException("The interfaces cannot be empty.");
        Il2Cpp.RegisterType(type, interfaces);
    }

    public static IntPtr CopyMethodInfoStruct(IntPtr ptr)
    {
        RequireIl2Cpp();
        if (ptr == IntPtr.Zero)
            throw new NullReferenceException("The ptr cannot be IntPtr.Zero.");
        return Il2Cpp.CopyMethodInfo(ptr);
    }
#else
    // The Mono build of Kiln never runs an Il2Cpp game, so here every member reports exactly that.

    private static Exception NotIl2Cpp() => new Exception("MelonLoader.InteropSupport can't be used on Non-Il2Cpp Games");

    public static bool IsGeneratedAssemblyType(Type type) => throw NotIl2Cpp();
    public static bool IsInheritedFromIl2CppObjectBase(Type type) => throw NotIl2Cpp();
    public static bool IsInjectedType(Type type) => throw NotIl2Cpp();
    public static IntPtr GetClassPointerForType(Type type) => throw NotIl2Cpp();
    public static IntPtr MethodBaseToIl2CppMethodInfoPointer(MethodBase method) => throw NotIl2Cpp();
    public static FieldInfo MethodBaseToIl2CppFieldInfo(MethodBase method) => throw NotIl2Cpp();
    public static T Il2CppObjectPtrToIl2CppObject<T>(IntPtr ptr) => throw NotIl2Cpp();
    public static int? GetIl2CppMethodCallerCount(MethodBase method) => throw NotIl2Cpp();
    public static void RegisterTypeInIl2CppDomain(Type type) => throw NotIl2Cpp();
    public static void RegisterTypeInIl2CppDomain(Type type, bool logSuccess) => throw NotIl2Cpp();
    public static void RegisterTypeInIl2CppDomainWithInterfaces(Type type, Type[] interfaces) => throw NotIl2Cpp();
    public static void RegisterTypeInIl2CppDomainWithInterfaces(Type type, Type[] interfaces, bool logSuccess) => throw NotIl2Cpp();
    public static IntPtr CopyMethodInfoStruct(IntPtr ptr) => throw NotIl2Cpp();
#endif
}
