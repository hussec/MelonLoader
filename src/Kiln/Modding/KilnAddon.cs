using System;
using System.Collections.Generic;
using Kiln.Events;
using Kiln.Logging;

namespace Kiln.Modding;

/// <summary>
/// What mods and plugins have in common. Derive from <see cref="KilnMod"/> or <see cref="KilnPlugin"/>,
/// override the moments you care about, and declare the class with <see cref="AddonAttribute"/>.
/// </summary>
public abstract class KilnAddon
{
    private readonly List<Action> _unsubscribe = new List<Action>();
    private bool _patched;
    private bool _readied;

    // Derived kinds live in this assembly only: the loader has to know every kind there is.
    internal KilnAddon() { }

    public abstract AddonKind Kind { get; }

    public AddonInfo Info { get; private set; }

    /// <summary>The loaded file this addon came from.</summary>
    public AddonAssembly Source { get; private set; }

    /// <summary>Writes log lines tagged with the addon's name.</summary>
    public Logger Log { get; private set; }

    /// <summary>A Harmony instance reserved for this addon. Its patches are removed on unload.</summary>
    public HarmonyLib.Harmony Harmony { get; private set; }

    public int Priority { get; private set; }
    public Argb Colour { get; private set; }
    public Argb AuthorColour { get; private set; }

    /// <summary>True between a successful <see cref="OnLoad"/> and <see cref="Unload"/>.</summary>
    public bool IsLoaded { get; private set; }

    internal bool AutoPatch { get; private set; }

    // ---- moments to override -------------------------------------------------------------

    /// <summary>The addon has been created and registered. Set up settings and state here.</summary>
    public virtual void OnLoad() { }

    /// <summary>
    /// Kiln has finished starting: every mod is loaded and patched and the engine connection is live.
    /// Addons loaded after start-up get this straight after <see cref="OnLoad"/>.
    /// </summary>
    public virtual void OnReady() { }

    public virtual void OnUpdate() { }
    public virtual void OnFixedUpdate() { }
    public virtual void OnLateUpdate() { }

    /// <summary>Unity's immediate-mode GUI pass.</summary>
    public virtual void OnGui() { }

    /// <summary>The game is closing.</summary>
    public virtual void OnQuit() { }

    /// <summary>The addon is being removed, either by request or because it failed.</summary>
    public virtual void OnUnload() { }

    /// <summary>A settings file was written. <paramref name="path"/> identifies which.</summary>
    public virtual void OnSettingsSaved(string path) { }

    /// <summary>A settings file was (re)read, for instance after the user edited it.</summary>
    public virtual void OnSettingsLoaded(string path) { }

    // ---- lifecycle, driven by the loader -------------------------------------------------

    internal void Bind(AddonCandidate candidate, AddonAssembly source)
    {
        Info = candidate.Info;
        Source = source;
        Priority = candidate.Priority;
        Colour = candidate.Colour ?? Argb.Sky;
        AuthorColour = candidate.AuthorColour ?? Argb.Silver;
        AutoPatch = candidate.AutoPatch;
        Log = new Logger(Info.Name, Colour);
        Harmony = new HarmonyLib.Harmony(Info.Id ?? source.Name);
    }

    /// <summary>Runs <see cref="OnLoad"/> and starts delivering events. Returns false when the addon threw.</summary>
    internal bool Load()
    {
        if (IsLoaded)
            return true;

        try
        {
            OnLoad();
        }
        catch (Exception failure)
        {
            Log.Error("Failed while loading and has been disabled:", failure);
            return false;
        }

        IsLoaded = true;
        Wire();
        return true;
    }

    /// <summary>Applies the assembly's Harmony patch classes, once, unless the addon opted out.</summary>
    internal void ApplyPatches()
    {
        if (_patched || !IsLoaded)
            return;
        _patched = true;

        if (!AutoPatch || !Source.ClaimAutoPatch())
            return;

        try
        {
            Harmony.PatchAll(Source.Assembly);
        }
        catch (Exception failure)
        {
            Log.Error("Could not apply Harmony patches:", failure);
        }
    }

    internal void Ready()
    {
        if (_readied || !IsLoaded)
            return;
        _readied = true;

        try
        {
            OnReady();
        }
        catch (Exception failure)
        {
            Log.Error("Unhandled exception in OnReady:", failure);
        }
    }

    /// <summary>Removes the addon: its events stop, its Harmony patches are reverted, and <see cref="OnUnload"/> runs.</summary>
    public void Unload(string reason = null)
    {
        if (!IsLoaded)
            return;
        IsLoaded = false;

        foreach (var undo in _unsubscribe)
            undo();
        _unsubscribe.Clear();

        try
        {
            Harmony.UnpatchSelf();
        }
        catch (Exception failure)
        {
            Log.Error("Could not remove Harmony patches:", failure);
        }

        try
        {
            OnUnload();
        }
        catch (Exception failure)
        {
            Log.Error("Unhandled exception in OnUnload:", failure);
        }

        AddonRegistry.Remove(this);
        Logging.Log.Core.Info(string.IsNullOrEmpty(reason)
            ? Info.Name + " was unloaded."
            : Info.Name + " was unloaded: " + reason);
        KilnEvents.AddonUnregistered.Raise(this);
    }

    // ---- event wiring ----------------------------------------------------------------------

    private void Wire()
    {
        Listen(KilnEvents.Update, nameof(OnUpdate), OnUpdate);
        Listen(KilnEvents.FixedUpdate, nameof(OnFixedUpdate), OnFixedUpdate);
        Listen(KilnEvents.LateUpdate, nameof(OnLateUpdate), OnLateUpdate);
        Listen(KilnEvents.Gui, nameof(OnGui), OnGui);
        Listen(KilnEvents.Quit, nameof(OnQuit), OnQuit);
        Listen(KilnEvents.SettingsSaved, nameof(OnSettingsSaved), OnSettingsSaved);
        Listen(KilnEvents.SettingsLoaded, nameof(OnSettingsLoaded), OnSettingsLoaded);
        WireKind();
    }

    /// <summary>Lets each kind hook up the moments only it has.</summary>
    private protected abstract void WireKind();

    // Most addons override two or three methods. Subscribing only those keeps the per-frame events
    // from calling into dozens of empty bodies.

    private protected void Listen(Signal signal, string method, Action handler)
    {
        if (!Overrides(method))
            return;
        signal.Subscribe(handler, Priority);
        _unsubscribe.Add(() => signal.Unsubscribe(handler));
    }

    private protected void Listen<T>(Signal<T> signal, string method, Action<T> handler)
    {
        if (!Overrides(method, typeof(T)))
            return;
        signal.Subscribe(handler, Priority);
        _unsubscribe.Add(() => signal.Unsubscribe(handler));
    }

    private protected void Listen<T1, T2>(Signal<T1, T2> signal, string method, Action<T1, T2> handler)
    {
        if (!Overrides(method, typeof(T1), typeof(T2)))
            return;
        signal.Subscribe(handler, Priority);
        _unsubscribe.Add(() => signal.Unsubscribe(handler));
    }

    private bool Overrides(string method, params Type[] parameters)
    {
        var found = GetType().GetMethod(method, parameters);
        if (found == null)
            return false;

        var declaredBy = found.DeclaringType;
        return declaredBy != typeof(KilnAddon) && declaredBy != typeof(KilnMod) && declaredBy != typeof(KilnPlugin);
    }

    public override string ToString() => Info?.ToString() ?? GetType().FullName;
}
