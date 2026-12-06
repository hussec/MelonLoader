using Kiln.Modding;

namespace Kiln.Events;

/// <summary>
/// Everything Kiln announces. Addons usually override the matching method on <see cref="KilnAddon"/>
/// instead; subscribe here when you need a priority, or are not an addon at all.
/// </summary>
public static class KilnEvents
{
    // ---- start-up, in the order it happens -------------------------------------------------

    /// <summary>Plugins are loaded; the game's own code has not run yet.</summary>
    public static readonly Signal PreInitialise = new Signal(fireOnce: true);

    /// <summary>The engine is up and about to load its first scene.</summary>
    public static readonly Signal GameStarting = new Signal(fireOnce: true);

    /// <summary>Kiln is about to load the Mods folder.</summary>
    public static readonly Signal ModsLoading = new Signal(fireOnce: true);

    /// <summary>Mods are loaded; Kiln is about to connect to the engine (coroutines, scene and frame events).</summary>
    public static readonly Signal EngineConnecting = new Signal(fireOnce: true);

    /// <summary>Start-up is complete: every mod is loaded and patched, and the engine connection is live.</summary>
    public static readonly Signal Started = new Signal(fireOnce: true);

    /// <summary>The first frame is about to run.</summary>
    public static readonly Signal FirstFrame = new Signal(fireOnce: true);

    // ---- every frame -------------------------------------------------------------------------

    public static readonly Signal Update = new Signal();
    public static readonly Signal FixedUpdate = new Signal();
    public static readonly Signal LateUpdate = new Signal();

    /// <summary>Unity's immediate-mode GUI pass. Can run several times per frame.</summary>
    public static readonly Signal Gui = new Signal();

    // ---- scenes: build index, then name ----------------------------------------------------

    public static readonly Signal<int, string> SceneLoaded = new Signal<int, string>();

    /// <summary>Raised one frame after <see cref="SceneLoaded"/>, when the scene's objects have woken up.</summary>
    public static readonly Signal<int, string> SceneReady = new Signal<int, string>();

    public static readonly Signal<int, string> SceneUnloaded = new Signal<int, string>();

    // ---- shutdown ----------------------------------------------------------------------------

    /// <summary>The game asked to quit. Another handler may still cancel it.</summary>
    public static readonly Signal Quitting = new Signal();

    /// <summary>The game is definitely closing. Last chance to save.</summary>
    public static readonly Signal Quit = new Signal(fireOnce: true);

    // ---- settings: path of the file involved -----------------------------------------------

    public static readonly Signal<string> SettingsSaved = new Signal<string>();
    public static readonly Signal<string> SettingsLoaded = new Signal<string>();

    // ---- addons ------------------------------------------------------------------------------

    public static readonly Signal<KilnAddon> AddonRegistered = new Signal<KilnAddon>();
    public static readonly Signal<KilnAddon> AddonUnregistered = new Signal<KilnAddon>();

    /// <summary>A file from Mods or Plugins was loaded into the process, before its addons are created.</summary>
    public static readonly Signal<AddonAssembly> AddonAssemblyLoaded = new Signal<AddonAssembly>();
}
