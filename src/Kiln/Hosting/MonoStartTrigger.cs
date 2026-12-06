#if !NET6_0_OR_GREATER
using System;
using System.Reflection;
using HarmonyLib;
using Kiln.Logging;

namespace Kiln.Hosting;

/// <summary>
/// Works out when the engine is ready on Mono games. Kiln is initialised while Mono is still starting,
/// long before Unity's managed code exists, so it waits for the engine assembly to load, patches a
/// method Unity calls once during boot, and starts the second phase from inside that call.
/// </summary>
internal static class MonoStartTrigger
{
    private static MethodBase _hooked;
    private static bool _fired;

    internal static void Arm()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            if (TryHook(assembly))
                return;

        AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
    }

    private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
    {
        if (TryHook(args.LoadedAssembly))
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
    }

    private static bool TryHook(Assembly assembly)
    {
        // Modular engines keep these types in CoreModule; older ones have a single UnityEngine.dll.
        var name = assembly.GetName().Name;
        if (name != "UnityEngine.CoreModule" && name != "UnityEngine")
            return false;

        try
        {
            const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var trigger = new HarmonyMethod(typeof(MonoStartTrigger), nameof(Fire));

            // Raised when the first scene becomes active: the earliest point at which the whole engine is usable.
            var sceneChanged = assembly.GetType("UnityEngine.SceneManagement.SceneManager", false)
                ?.GetMethod("Internal_ActiveSceneChanged", hidden);
            if (sceneChanged != null)
            {
                Loader.Harmony.Patch(sceneChanged, prefix: trigger);
                _hooked = sceneChanged;
                return true;
            }

            // Engines from before SceneManager existed: display set-up is the closest equivalent.
            var displays = assembly.GetType("UnityEngine.Display", false)
                ?.GetMethod("RecreateDisplayList", hidden);
            if (displays != null)
            {
                Loader.Harmony.Patch(displays, postfix: trigger);
                _hooked = displays;
                return true;
            }

            Log.Core.Error("Found " + name + " but nothing in it to start from, so mods will not load. This engine version may be too old or too new.");
        }
        catch (Exception failure)
        {
            Log.Core.Error("Could not hook the engine's start-up in " + name + ":", failure);
        }

        // Either way there is nothing more to try in later assemblies.
        return true;
    }

    private static void Fire()
    {
        if (_fired)
            return;
        _fired = true;

        try
        {
            Loader.Harmony.Unpatch(_hooked, HarmonyPatchType.All, Loader.Harmony.Id);
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Could not remove the start-up hook: " + failure.Message);
        }

        NativeBridge.Start();
    }
}
#endif
