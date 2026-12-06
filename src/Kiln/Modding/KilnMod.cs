using Kiln.Events;

namespace Kiln.Modding;

/// <summary>
/// An addon loaded from the Mods folder once the engine is running. This is what most people want.
/// </summary>
public abstract class KilnMod : KilnAddon
{
    public sealed override AddonKind Kind => AddonKind.Mod;

    /// <summary>A scene finished loading. <paramref name="buildIndex"/> is -1 for scenes outside the build list.</summary>
    public virtual void OnSceneLoaded(int buildIndex, string sceneName) { }

    /// <summary>One frame after <see cref="OnSceneLoaded"/>: the scene's objects have woken up.</summary>
    public virtual void OnSceneReady(int buildIndex, string sceneName) { }

    public virtual void OnSceneUnloaded(int buildIndex, string sceneName) { }

    private protected override void WireKind()
    {
        Listen(KilnEvents.SceneLoaded, nameof(OnSceneLoaded), OnSceneLoaded);
        Listen(KilnEvents.SceneReady, nameof(OnSceneReady), OnSceneReady);
        Listen(KilnEvents.SceneUnloaded, nameof(OnSceneUnloaded), OnSceneUnloaded);
    }
}
