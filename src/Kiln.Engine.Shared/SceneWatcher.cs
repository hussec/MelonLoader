using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kiln.Logging;

namespace Kiln.Engine;

/// <summary>
/// Turns the engine's scene notifications into Kiln's three scene events: loaded, ready (one frame
/// later, once the scene's own objects have started) and unloaded.
/// </summary>
/// <remarks>
/// Rather than subscribing to SceneManager's public events, this intercepts the internal methods the
/// engine calls to raise them. That needs none of the engine's delegate types, and it puts Kiln ahead of
/// every listener the game has registered.
/// </remarks>
internal static class SceneWatcher
{
    private const string SceneManagerName = "UnityEngine.SceneManagement.SceneManager";
    private const string LoadedMethod = "Internal_SceneLoaded";
    private const string UnloadedMethod = "Internal_SceneUnloaded";

    private struct Arrival
    {
        public int BuildIndex;
        public string Name;
    }

    // A scene waits in Fresh until the next frame begins and in Settled for the frame after that. Two
    // lists rather than one with flags, so a handler that loads another scene never disturbs a loop.
    private static readonly List<Arrival> Fresh = new List<Arrival>();
    private static readonly List<Arrival> Settled = new List<Arrival>();

    /// <summary>
    /// Starts intercepting scene loads. False when this engine offers nothing to intercept, or the
    /// interception could not be put in place; the caller then has no scene to wait for.
    /// </summary>
    internal static bool Install()
    {
        var manager = FindSceneManager();
        if (manager == null)
        {
            Log.Core.Debug("This engine has no SceneManager.");
            return false;
        }

        var loaded = FindNotifier(manager, LoadedMethod);
        if (loaded == null)
        {
            Log.Core.Debug("SceneManager." + LoadedMethod + " does not exist in this engine version, or was stripped from the game.");
            return false;
        }

        return Intercept(loaded, FindNotifier(manager, UnloadedMethod));
    }

    private static Type FindSceneManager()
    {
        // Engines from 2017.2 on keep it in the core module; before that everything was one assembly.
        foreach (var assemblyName in new[] { "UnityEngine.CoreModule", "UnityEngine" })
        {
            try
            {
                var type = Assembly.Load(assemblyName).GetType(SceneManagerName, false);
                if (type != null)
                    return type;
            }
            catch (Exception)
            {
                // No assembly of that name in this game; the other candidate may still exist.
            }
        }

        return null;
    }

    private static MethodInfo FindNotifier(Type manager, string name)
    {
        // Private in the engine itself, public in the wrappers generated for Il2Cpp games.
        const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        try
        {
            return manager.GetMethod(name, anyStatic);
        }
        catch (AmbiguousMatchException)
        {
            return null;
        }
    }

    /// <summary>
    /// Kept apart from <see cref="Install"/> on purpose: this and <see cref="Patch"/> are the first code to
    /// mention <see cref="SceneHooks"/>, and they must only ever run on engines that have a Scene type.
    /// </summary>
    private static bool Intercept(MethodInfo loaded, MethodInfo unloaded)
    {
        if (!Patch(loaded, nameof(SceneHooks.BeforeLoadedNotice)))
            return false;

        if (unloaded == null || !Patch(unloaded, nameof(SceneHooks.BeforeUnloadedNotice)))
            Log.Core.Warn("Scene unloads cannot be observed in this game, so mods will not be told about them.");

        return true;
    }

    private static bool Patch(MethodInfo notifier, string hook)
    {
        try
        {
            // The core's Harmony instance, so these patches are undone with the rest when the game closes.
            Loader.Harmony.Patch(notifier, prefix: new HarmonyMethod(typeof(SceneHooks), hook));
            Log.Core.Debug("Intercepting SceneManager." + notifier.Name + ".");
            return true;
        }
        catch (Exception failure)
        {
            Log.Core.Error("SceneManager." + notifier.Name + " could not be intercepted:", failure);
            return false;
        }
    }

    internal static void Arrived(int buildIndex, string name)
    {
        // Usually a no-op. For the first scene of the session this is what brings the behaviour to life,
        // and it doubles as a safety net should the game have destroyed it without our noticing.
        KilnBehaviour.EnsureExists();

        Fresh.Add(new Arrival { BuildIndex = buildIndex, Name = name });
        EngineConnector.Host.SceneLoaded(buildIndex, name);
    }

    internal static void Departed(int buildIndex, string name)
        => EngineConnector.Host.SceneUnloaded(buildIndex, name);

    /// <summary>Called at the start of every frame, before the frame itself is reported.</summary>
    internal static void Tick()
    {
        if (Settled.Count > 0)
        {
            var due = Settled.ToArray();
            Settled.Clear();

            foreach (var scene in due)
                EngineConnector.Host.SceneReady(scene.BuildIndex, scene.Name);
        }

        if (Fresh.Count > 0)
        {
            // The load notice comes while the scene's objects are still waking up. They get this whole
            // frame to start; the scene is reported as ready at the beginning of the next.
            Settled.AddRange(Fresh);
            Fresh.Clear();
        }
    }

    internal static void ReportHookFailure(string what, Exception failure)
        => Log.Core.Error("A scene " + what + " could not be passed on to mods:", failure);
}
