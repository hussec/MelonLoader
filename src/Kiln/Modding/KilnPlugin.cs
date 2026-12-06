using Kiln.Events;

namespace Kiln.Modding;

/// <summary>
/// An addon loaded from the Plugins folder before the game starts. Plugins can prepare things mods
/// rely on, but the engine does not exist yet when they load: do not touch Unity types in
/// <see cref="KilnAddon.OnLoad"/> or <see cref="OnPreInitialise"/>.
/// </summary>
public abstract class KilnPlugin : KilnAddon
{
    public sealed override AddonKind Kind => AddonKind.Plugin;

    /// <summary>Every plugin is loaded; the game's own code has not run yet.</summary>
    public virtual void OnPreInitialise() { }

    /// <summary>The engine is up and about to load its first scene.</summary>
    public virtual void OnGameStarting() { }

    /// <summary>Kiln is about to load the Mods folder.</summary>
    public virtual void OnModsLoading() { }

    /// <summary>Mods are loaded; Kiln is about to connect to the engine.</summary>
    public virtual void OnEngineConnecting() { }

    private protected override void WireKind()
    {
        Listen(KilnEvents.PreInitialise, nameof(OnPreInitialise), OnPreInitialise);
        Listen(KilnEvents.GameStarting, nameof(OnGameStarting), OnGameStarting);
        Listen(KilnEvents.ModsLoading, nameof(OnModsLoading), OnModsLoading);
        Listen(KilnEvents.EngineConnecting, nameof(OnEngineConnecting), OnEngineConnecting);
    }
}
