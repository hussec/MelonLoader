using System;
using Kiln.Events;
using Kiln.Modding;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>
/// Pairs one melon with the Kiln addon that stands in for it, and turns Kiln's moments into the
/// melon's callbacks.
/// </summary>
/// <remarks>
/// <para>
/// Kiln's two addon kinds have different base classes, so there are two thin adapter classes
/// (<see cref="MelonModAdapter"/>, <see cref="MelonPluginAdapter"/>); everything they share is here.
/// </para>
/// <para>The mapping, in the order things happen:</para>
/// <list type="bullet">
/// <item>OnLoad: OnEarlyInitializeMelon, then for mods OnPreSupportModule (MelonLoader calls it at that point too).</item>
/// <item>Plugins only: PreInitialise, GameStarting, ModsLoading (OnPreModsLoaded, then the obsolete OnApplicationStart), EngineConnecting (OnPreSupportModule).</item>
/// <item>OnReady: the obsolete OnApplicationStart (mods) or OnApplicationStarted (plugins), then OnInitializeMelon.</item>
/// <item>FirstFrame: the obsolete OnApplicationLateStart, then OnLateInitializeMelon.</item>
/// <item>Update, FixedUpdate, LateUpdate, Gui, scene moments, settings saved and loaded: one to one.</item>
/// <item>Quitting: OnApplicationQuit. OnQuit and OnUnload: OnDeinitializeMelon, once.</item>
/// </list>
/// <para>
/// FirstFrame and Quitting are not addon moments in Kiln, so the driver subscribes to those two
/// signals itself.
/// </para>
/// </remarks>
internal sealed class MelonDriver
{
    internal readonly MelonBase Melon;
    internal readonly KilnAddon Addon;

    private readonly MelonMod _mod;
    private readonly MelonPlugin _plugin;

    // Kiln subscribes an addon to a per-frame signal when the addon class overrides the method, and the
    // adapters override all of them. These flags restore the saving for melons that do not.
    private readonly bool _update, _fixedUpdate, _lateUpdate, _gui;

    private bool _lateStarted;

    private MelonDriver(MelonBase melon, KilnAddon addon)
    {
        Melon = melon;
        Addon = addon;
        _mod = melon as MelonMod;
        _plugin = melon as MelonPlugin;

        var type = melon.GetType();
        _update = Overrides(type, nameof(MelonBase.OnUpdate));
        _fixedUpdate = Overrides(type, nameof(MelonBase.OnFixedUpdate));
        _lateUpdate = Overrides(type, nameof(MelonBase.OnLateUpdate));
        _gui = Overrides(type, nameof(MelonBase.OnGUI));
    }

    internal static KilnAddon CreateAddon(MelonBase melon)
    {
        if (melon.IsPlugin)
        {
            var plugin = new MelonPluginAdapter();
            plugin.Driver = new MelonDriver(melon, plugin);
            return plugin;
        }

        var mod = new MelonModAdapter();
        mod.Driver = new MelonDriver(melon, mod);
        return mod;
    }

    private static bool Overrides(Type type, string method)
        => type.GetMethod(method, Type.EmptyTypes)?.DeclaringType != typeof(MelonBase);

    // ---- start-up ------------------------------------------------------------------------------

    internal void Load()
    {
        Melon.Driver = this;
        Melon.LoggerInstance = new MelonLogger.Instance(Addon.Log);
        Melon.HarmonyInstance = Addon.Harmony;

        MelonBase.OnMelonInitializing.Invoke(Melon);

        // A melon may subscribe to events from its early initialisation, which requires it to count
        // as registered already.
        Melon.MarkRegistered();

        try
        {
            Melon.OnEarlyInitializeMelon();
            if (_mod != null)
                Melon.OnPreSupportModule();
        }
        catch
        {
            // Rethrown so Kiln reports the failure and drops the addon.
            Melon.MarkUnregistered();
            Melon.Driver = null;
            throw;
        }

        KilnEvents.FirstFrame.Subscribe(LateStart, Addon.Priority);
        KilnEvents.Quitting.Subscribe(QuitRequested, Addon.Priority);

        Melon.OnRegister.Invoke();
        MelonBase.OnMelonRegistered.Invoke(Melon);
    }

    internal void Ready()
    {
        if (_mod != null)
            Run(Melon.CallRetiredApplicationStart);
        else
            Run(_plugin.OnApplicationStarted);

        Run(Melon.OnInitializeMelon);

        // A melon loaded after the first frame gets its late start straight away, as in MelonLoader.
        if (KilnEvents.FirstFrame.HasFired)
            LateStart();
    }

    private void LateStart()
    {
        if (_lateStarted || !Melon.Registered)
            return;
        _lateStarted = true;

        Run(Melon.CallRetiredApplicationLateStart);
        Run(Melon.OnLateInitializeMelon);
    }

    // ---- plugin-only moments -------------------------------------------------------------------

    internal void PreInitialise() => Run(_plugin.OnPreInitialization);
    internal void GameStarting() => Run(_plugin.OnApplicationEarlyStart);

    internal void ModsLoading()
    {
        Run(_plugin.OnPreModsLoaded);
        Run(Melon.CallRetiredApplicationStart);
    }

    internal void EngineConnecting() => Run(Melon.OnPreSupportModule);

    // ---- every frame ---------------------------------------------------------------------------
    // Written out rather than passed through Run: these are hot, and a delegate per call is waste.

    internal void Update()
    {
        if (!_update)
            return;
        try { Melon.OnUpdate(); }
        catch (Exception failure) { Faults.Report(Melon, failure); }
    }

    internal void FixedUpdate()
    {
        if (!_fixedUpdate)
            return;
        try { Melon.OnFixedUpdate(); }
        catch (Exception failure) { Faults.Report(Melon, failure); }
    }

    internal void LateUpdate()
    {
        if (!_lateUpdate)
            return;
        try { Melon.OnLateUpdate(); }
        catch (Exception failure) { Faults.Report(Melon, failure); }
    }

    internal void Gui()
    {
        if (!_gui)
            return;
        try { Melon.OnGUI(); }
        catch (Exception failure) { Faults.Report(Melon, failure); }
    }

    // ---- scenes (mods only) --------------------------------------------------------------------

    internal void SceneLoaded(int buildIndex, string sceneName)
    {
        Run(() => _mod.OnSceneWasLoaded(buildIndex, sceneName));
        Run(() => _mod.CallRetiredLevelLoaded(buildIndex));
    }

    internal void SceneReady(int buildIndex, string sceneName)
    {
        Run(() => _mod.OnSceneWasInitialized(buildIndex, sceneName));
        Run(() => _mod.CallRetiredLevelInitialized(buildIndex));
    }

    internal void SceneUnloaded(int buildIndex, string sceneName)
        => Run(() => _mod.OnSceneWasUnloaded(buildIndex, sceneName));

    // ---- settings ------------------------------------------------------------------------------

    internal void SettingsSaved(string path)
    {
        Run(() => Melon.OnPreferencesSaved(path));
        Run(Melon.OnPreferencesSaved);
        Run(Melon.CallRetiredSettingsApplied);
    }

    internal void SettingsLoaded(string path)
    {
        Run(() => Melon.OnPreferencesLoaded(path));
        Run(Melon.OnPreferencesLoaded);
    }

    // ---- shutdown ------------------------------------------------------------------------------

    private void QuitRequested() => Run(Melon.OnApplicationQuit);

    /// <summary>
    /// Ends the melon's life: reached when Kiln unloads the addon and when the game closes for good.
    /// MelonLoader deinitialises melons in both cases, so both lead here; it only happens once.
    /// </summary>
    internal void Deinitialise()
    {
        if (!Melon.Registered)
            return;

        KilnEvents.FirstFrame.Unsubscribe(LateStart);
        KilnEvents.Quitting.Unsubscribe(QuitRequested);

        Run(Melon.OnDeinitializeMelon);

        Melon.MarkUnregistered();
        Melon.Driver = null;

        Melon.OnUnregister.Invoke();
        MelonBase.OnMelonUnregistered.Invoke(Melon);
        Melon.MelonAssembly.NoteUnregistered();
    }

    // A melon that throws is reported under its own name and must not disturb its neighbours.
    private void Run(Action callback)
    {
        if (!Melon.Registered)
            return;

        try
        {
            callback();
        }
        catch (Exception failure)
        {
            Faults.Report(Melon, failure);
        }
    }
}

/// <summary>The Kiln mod that stands in for a <see cref="MelonMod"/>. Overrides every moment; see <see cref="MelonDriver"/>.</summary>
internal sealed class MelonModAdapter : KilnMod
{
    internal MelonDriver Driver;

    public override void OnLoad() => Driver.Load();
    public override void OnReady() => Driver.Ready();
    public override void OnUpdate() => Driver.Update();
    public override void OnFixedUpdate() => Driver.FixedUpdate();
    public override void OnLateUpdate() => Driver.LateUpdate();
    public override void OnGui() => Driver.Gui();
    public override void OnQuit() => Driver.Deinitialise();
    public override void OnUnload() => Driver.Deinitialise();
    public override void OnSettingsSaved(string path) => Driver.SettingsSaved(path);
    public override void OnSettingsLoaded(string path) => Driver.SettingsLoaded(path);

    public override void OnSceneLoaded(int buildIndex, string sceneName) => Driver.SceneLoaded(buildIndex, sceneName);
    public override void OnSceneReady(int buildIndex, string sceneName) => Driver.SceneReady(buildIndex, sceneName);
    public override void OnSceneUnloaded(int buildIndex, string sceneName) => Driver.SceneUnloaded(buildIndex, sceneName);
}

/// <summary>The Kiln plugin that stands in for a <see cref="MelonPlugin"/>. Overrides every moment; see <see cref="MelonDriver"/>.</summary>
internal sealed class MelonPluginAdapter : KilnPlugin
{
    internal MelonDriver Driver;

    public override void OnLoad() => Driver.Load();
    public override void OnReady() => Driver.Ready();
    public override void OnUpdate() => Driver.Update();
    public override void OnFixedUpdate() => Driver.FixedUpdate();
    public override void OnLateUpdate() => Driver.LateUpdate();
    public override void OnGui() => Driver.Gui();
    public override void OnQuit() => Driver.Deinitialise();
    public override void OnUnload() => Driver.Deinitialise();
    public override void OnSettingsSaved(string path) => Driver.SettingsSaved(path);
    public override void OnSettingsLoaded(string path) => Driver.SettingsLoaded(path);

    public override void OnPreInitialise() => Driver.PreInitialise();
    public override void OnGameStarting() => Driver.GameStarting();
    public override void OnModsLoading() => Driver.ModsLoading();
    public override void OnEngineConnecting() => Driver.EngineConnecting();
}
