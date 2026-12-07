using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MelonLoader;

/// <summary>The shared base of <see cref="MelonMod"/> and <see cref="MelonPlugin"/>; keeps one registry per kind.</summary>
public abstract class MelonTypeBase<T> : MelonBase where T : MelonTypeBase<T>
{
    private static readonly List<T> RegisteredOfKind = new List<T>();

    public new static ReadOnlyCollection<T> RegisteredMelons
    {
        get
        {
            lock (RegisteredOfKind)
                return new List<T>(RegisteredOfKind).AsReadOnly();
        }
    }

    /// <summary>"Mod" or "Plugin".</summary>
    public static string TypeName { get; protected internal set; }

    public sealed override string MelonTypeName => TypeName;

    public static void ExecuteAll(LemonAction<T> func, bool unregisterOnFail = false, string unregistrationReason = null)
    {
        List<T> current;
        lock (RegisteredOfKind)
            current = new List<T>(RegisteredOfKind);

        ExecuteList(func, current, unregisterOnFail, unregistrationReason);
    }

    private protected sealed override void TrackByKind(bool registered)
    {
        lock (RegisteredOfKind)
        {
            if (registered)
                RegisteredOfKind.Add((T)this);
            else
                RegisteredOfKind.Remove((T)this);
        }
    }
}

/// <summary>
/// A MelonLoader mod. Kiln loads it in its mod stage, paired with a <c>KilnMod</c>.
/// </summary>
public abstract class MelonMod : MelonTypeBase<MelonMod>
{
    static MelonMod() => TypeName = "Mod";

    /// <summary>Kiln's SceneLoaded moment.</summary>
    public virtual void OnSceneWasLoaded(int buildIndex, string sceneName) { }

    /// <summary>Kiln's SceneReady moment: the scene's objects have had their first frame.</summary>
    public virtual void OnSceneWasInitialized(int buildIndex, string sceneName) { }

    /// <summary>Kiln's SceneUnloaded moment.</summary>
    public virtual void OnSceneWasUnloaded(int buildIndex, string sceneName) { }

    /// <summary>Runs alongside <see cref="OnSceneWasLoaded"/>.</summary>
    [Obsolete("Override OnSceneWasLoaded instead. This will be removed in a future update.", true)]
    public virtual void OnLevelWasLoaded(int level) { }

    /// <summary>Runs alongside <see cref="OnSceneWasInitialized"/>.</summary>
    [Obsolete("Override OnSceneWasInitialized instead. This will be removed in a future update.", true)]
    public virtual void OnLevelWasInitialized(int level) { }

    [Obsolete] internal void CallRetiredLevelLoaded(int level) => OnLevelWasLoaded(level);
    [Obsolete] internal void CallRetiredLevelInitialized(int level) => OnLevelWasInitialized(level);
}

/// <summary>
/// A MelonLoader plugin. Kiln loads it in its plugin stage, before the engine starts, paired with a
/// <c>KilnPlugin</c>.
/// </summary>
public abstract class MelonPlugin : MelonTypeBase<MelonPlugin>
{
    static MelonPlugin() => TypeName = "Plugin";

    internal sealed override bool IsPlugin => true;

    /// <summary>Kiln's PreInitialise moment.</summary>
    public virtual void OnPreInitialization() { }

    /// <summary>Kiln's GameStarting moment.</summary>
    public virtual void OnApplicationEarlyStart() { }

    /// <summary>Kiln's ModsLoading moment.</summary>
    public virtual void OnPreModsLoaded() { }

    /// <summary>Kiln's OnReady moment, just before <see cref="MelonBase.OnInitializeMelon"/>.</summary>
    public virtual void OnApplicationStarted() { }
}

/// <summary>Quick access to the running instance of a melon class.</summary>
public static class Melon<T> where T : MelonBase
{
    private static T _instance;

    public static T Instance
    {
        get
        {
            if (_instance == null || !_instance.Registered)
                _instance = MelonAssembly.FindMelonInstance<T>();
            return _instance;
        }
    }

    public static MelonLogger.Instance Logger => Instance?.LoggerInstance;
}
