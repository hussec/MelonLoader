namespace MelonLoader;

/// <summary>
/// The loader-wide events of the MelonLoader API. Each one is raised from the Kiln signal named beside
/// it; the wiring lives in <see cref="Kiln.MelonCompat.EventBridge"/>.
/// </summary>
public static class MelonEvents
{
    /// <summary>Raised from KilnEvents.PreInitialise: plugins are loaded, the engine is not running yet.</summary>
    public static readonly MelonEvent OnPreInitialization = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.GameStarting.</summary>
    public static readonly MelonEvent OnApplicationEarlyStart = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.ModsLoading, just before mods are loaded.</summary>
    public static readonly MelonEvent OnPreModsLoaded = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.EngineConnecting, just before Kiln connects to the engine.</summary>
    public static readonly MelonEvent OnPreSupportModule = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.Started: everything is loaded and patched.</summary>
    public static readonly MelonEvent OnApplicationStart = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.FirstFrame.</summary>
    public static readonly MelonEvent OnApplicationLateStart = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.Quit: the game is closing and nothing can stop it.</summary>
    public static readonly MelonEvent OnApplicationDefiniteQuit = new MelonEvent(true);

    /// <summary>Raised from KilnEvents.Quitting: the game was asked to close.</summary>
    public static readonly MelonEvent OnApplicationQuit = new MelonEvent();

    public static readonly MelonEvent OnUpdate = new MelonEvent();
    public static readonly MelonEvent OnFixedUpdate = new MelonEvent();
    public static readonly MelonEvent OnLateUpdate = new MelonEvent();
    public static readonly MelonEvent OnGUI = new MelonEvent();

    /// <summary>Raised from KilnEvents.SceneLoaded.</summary>
    public static readonly MelonEvent<int, string> OnSceneWasLoaded = new MelonEvent<int, string>();

    /// <summary>Raised from KilnEvents.SceneReady.</summary>
    public static readonly MelonEvent<int, string> OnSceneWasInitialized = new MelonEvent<int, string>();

    /// <summary>Raised from KilnEvents.SceneUnloaded.</summary>
    public static readonly MelonEvent<int, string> OnSceneWasUnloaded = new MelonEvent<int, string>();
}
