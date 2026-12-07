#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using Il2CppInterop.Runtime.Injection;
using Kiln.Logging;

namespace Kiln.Interop;

/// <summary>
/// Makes managed classes known to the game's runtime. Requests can arrive at any time - an addon's
/// assembly is loaded long before the game's runtime is ready for it - so early ones are held and
/// carried out the moment it is.
/// </summary>
internal static class TypeRegistration
{
    private static readonly object Sync = new();
    private static readonly List<KeyValuePair<Type, Type[]>> Waiting = new();
    private static readonly HashSet<Type> Handled = new();

    private static bool _open;

    /// <summary>Registers <paramref name="type"/> now, or as soon as that becomes possible.</summary>
    internal static void Request(Type type, Type[] interfaces)
    {
        lock (Sync)
        {
            if (!_open)
            {
                Waiting.Add(new KeyValuePair<Type, Type[]>(type, interfaces));
                return;
            }

            Register(type, interfaces);
        }
    }

    /// <summary>Requests every class in <paramref name="assembly"/> that carries <see cref="RegisterInIl2CppAttribute"/>.</summary>
    internal static void RequestMarked(Assembly assembly)
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partial)
        {
            // Some types depend on something that is not installed. The rest are still worth having.
            types = partial.Types;
        }

        foreach (var type in types)
        {
            var marker = type?.GetCustomAttribute<RegisterInIl2CppAttribute>(false);
            if (marker == null)
                continue;

            try
            {
                Request(type, marker.Interfaces);
            }
            catch (Exception failure)
            {
                Log.Core.Error("Could not register " + type.FullName + " with the game's runtime:", failure);
            }
        }
    }

    /// <summary>Called once the interop runtime is up: carries out everything held back and stops holding.</summary>
    internal static void Open()
    {
        KeyValuePair<Type, Type[]>[] held;
        lock (Sync)
        {
            _open = true;
            held = Waiting.ToArray();
            Waiting.Clear();
        }

        foreach (var request in held)
        {
            try
            {
                lock (Sync)
                    Register(request.Key, request.Value);
            }
            catch (Exception failure)
            {
                Log.Core.Error("Could not register " + request.Key.FullName + " with the game's runtime:", failure);
            }
        }
    }

    private static void Register(Type type, Type[] interfaces)
    {
        if (Handled.Contains(type))
            return;

        // The injector registers an unregistered base class on the way, but without interfaces.
        // A base that asked for some has to go first, so that it gets them.
        var parent = type.BaseType;
        var parentMarker = parent?.GetCustomAttribute<RegisterInIl2CppAttribute>(false);
        if (parentMarker != null)
            Register(parent, parentMarker.Interfaces);

        var options = interfaces != null && interfaces.Length != 0
            ? new RegisterTypeOptions { LogSuccess = false, Interfaces = interfaces }
            : new RegisterTypeOptions { LogSuccess = false };
        ClassInjector.RegisterTypeInIl2Cpp(type, options);

        Handled.Add(type);
        Log.Core.Debug("Registered " + type.FullName + " with the game's runtime");
    }
}
#endif
