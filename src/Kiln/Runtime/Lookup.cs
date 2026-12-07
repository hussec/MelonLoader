using System;
using System.Reflection;
using HarmonyLib;

namespace Kiln.Runtime;

/// <summary>
/// Reflection lookups for the fixes in this folder. They all reach into other people's internals, which
/// move between releases, so a miss throws with the name of what was not found instead of surfacing
/// later as a null reference somewhere inside Harmony.
/// </summary>
internal static class Lookup
{
    private const BindingFlags Anything =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    internal static Type Type(Assembly assembly, string fullName)
        => assembly.GetType(fullName, false)
           ?? throw new MissingMemberException(assembly.GetName().Name + " has no type " + fullName + ".");

    /// <summary>Finds a method by name, and by exact parameter types when any are given.</summary>
    internal static MethodInfo Method(Type type, string name, params Type[] parameters)
    {
        var method = parameters == null || parameters.Length == 0
            ? FindByName(type, name)
            : type.GetMethod(name, Anything, null, parameters, null);

        return method ?? throw new MissingMemberException(type.FullName + " has no method " + name + ".");
    }

    internal static FieldInfo Field(Type type, string name)
        => type.GetField(name, Anything)
           ?? throw new MissingMemberException(type.FullName + " has no field " + name + ".");

    internal static MethodInfo Getter(Type type, string property)
    {
        var getter = type.GetProperty(property, Anything)?.GetGetMethod(true);
        return getter ?? throw new MissingMemberException(type.FullName + " has no readable property " + property + ".");
    }

    /// <summary>Wraps one of our own static methods for use as a Harmony prefix, postfix or transpiler.</summary>
    internal static HarmonyMethod Patch(Type holder, string name)
        => new HarmonyMethod(Method(holder, name));

    private static MethodInfo FindByName(Type type, string name)
    {
        MethodInfo found = null;
        foreach (var candidate in type.GetMethods(Anything | BindingFlags.DeclaredOnly))
        {
            if (candidate.Name != name)
                continue;
            if (found != null)
                throw new AmbiguousMatchException(type.FullName + " has several methods named " + name + "; say which by its parameters.");
            found = candidate;
        }
        return found;
    }
}
