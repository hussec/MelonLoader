using System;
using System.Reflection;
using Kiln.MelonCompat;

namespace MelonLoader;

/// <summary>
/// Marks a class deriving from an Il2Cpp type so that it is registered with the game's runtime when
/// its assembly loads. Does nothing on a Mono game.
/// </summary>
/// <remarks>The <c>logSuccess</c> argument has no effect: Kiln reports registrations in its debug log only.</remarks>
[AttributeUsage(AttributeTargets.Class)]
public class RegisterTypeInIl2Cpp : Attribute
{
    internal bool LogSuccess = true;

    public RegisterTypeInIl2Cpp() { }
    public RegisterTypeInIl2Cpp(bool logSuccess) { LogSuccess = logSuccess; }

    public static bool TryRegisterAssembly(Assembly asm, out string errorMsg)
        => Il2CppAttributeSupport.Try(asm, out errorMsg);

    /// <summary>Registers every marked class in an assembly, now or as soon as the game's runtime is ready.</summary>
    public static void RegisterAssembly(Assembly asm) => Il2CppRegistration.Queue(asm);
}

/// <summary>
/// As <see cref="RegisterTypeInIl2Cpp"/>, for a class that also implements Il2Cpp interfaces.
/// </summary>
/// <remarks>
/// One pass over an assembly handles both attributes, so <see cref="RegisterAssembly"/> here and on
/// <see cref="RegisterTypeInIl2Cpp"/> do the same thing.
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
public class RegisterTypeInIl2CppWithInterfaces : Attribute
{
    internal bool LogSuccess = true;
    internal bool GetInterfacesFromType;
    internal Type[] Interfaces;

    public RegisterTypeInIl2CppWithInterfaces()
    {
        GetInterfacesFromType = true;
    }

    public RegisterTypeInIl2CppWithInterfaces(bool logSuccess)
    {
        LogSuccess = logSuccess;
        GetInterfacesFromType = true;
    }

    public RegisterTypeInIl2CppWithInterfaces(params Type[] interfaces)
    {
        Interfaces = interfaces;
    }

    public RegisterTypeInIl2CppWithInterfaces(bool logSuccess, params Type[] interfaces)
    {
        LogSuccess = logSuccess;
        Interfaces = interfaces;
    }

    public static bool TryRegisterAssembly(Assembly asm, out string errorMsg)
        => Il2CppAttributeSupport.Try(asm, out errorMsg);

    public static void RegisterAssembly(Assembly asm) => Il2CppRegistration.Queue(asm);
}

internal static class Il2CppAttributeSupport
{
    internal static bool Try(Assembly assembly, out string error)
    {
        error = string.Empty;
        try
        {
            Il2CppRegistration.Queue(assembly);
            return true;
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            return false;
        }
    }
}
