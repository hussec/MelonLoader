using System;
using System.Reflection;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>
/// Carries out [RegisterTypeInIl2Cpp] and [RegisterTypeInIl2CppWithInterfaces].
/// </summary>
/// <remarks>
/// MelonLoader keeps its own queue of assemblies until its support module is up. Kiln's interop layer
/// already holds registrations back until the game's runtime can take them, so the marked classes are
/// simply handed over as soon as their assembly is seen.
/// </remarks>
internal static class Il2CppRegistration
{
    internal static void Queue(Assembly assembly)
    {
        if (assembly == null || !Platform.IsIl2Cpp)
            return;

#if NET6_0_OR_GREATER
        foreach (Type type in assembly.GetValidTypes())
        {
            Type[] interfaces = null;
            bool marked = false;

            foreach (object attribute in type.GetCustomAttributes(false))
            {
                if (attribute is RegisterTypeInIl2CppWithInterfaces withInterfaces)
                {
                    marked = true;
                    interfaces = withInterfaces.GetInterfacesFromType ? type.GetInterfaces() : withInterfaces.Interfaces;
                }
                else if (attribute is RegisterTypeInIl2Cpp)
                {
                    marked = true;
                }
            }

            if (marked)
                Kiln.Interop.Il2Cpp.RegisterType(type, interfaces ?? Type.EmptyTypes);
        }
#endif
    }
}
