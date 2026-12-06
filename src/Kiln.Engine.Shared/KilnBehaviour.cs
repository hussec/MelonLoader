using UnityEngine;
#if IL2CPP
using System;
using Il2CppInterop.Runtime;
#endif

namespace Kiln.Engine;

/// <summary>
/// Kiln's foothold inside the running game: a component on an object of its own, through which the
/// engine's per-frame messages, its quit notifications and all of Kiln's coroutines flow.
/// </summary>
/// <remarks>
/// Only Unity's messages are instance members. On Il2Cpp every instance method of this class is exported
/// to the game's runtime, so anything that is not a message is kept static.
/// </remarks>
internal sealed class KilnBehaviour : MonoBehaviour
{
    private static KilnBehaviour s_current;
    private static bool s_firstFrameReported;
    private static bool s_quitRequested;
    private static bool s_closed;

#if IL2CPP
    // The runtime builds the managed half of an injected class from the native object's address.
    public KilnBehaviour(IntPtr pointer) : base(pointer) { }
#endif

    /// <summary>Creates the behaviour unless a living one already exists.</summary>
    internal static void EnsureExists()
    {
        // Unity's own null test, so an instance the game has destroyed counts as gone.
        if (s_closed || s_current != null)
            return;

        var carrier = new GameObject(KilnInfo.Name);

        // Scene changes must not take the object with them, and DontSave keeps it out of the engine's
        // object searches, which is how games usually find things to tidy away.
        DontDestroyOnLoad(carrier);
        carrier.hideFlags = HideFlags.DontSave;

#if IL2CPP
        // The generic AddComponent only works for types the game itself was compiled with.
        s_current = carrier.AddComponent(Il2CppType.Of<KilnBehaviour>()).Cast<KilnBehaviour>();
#else
        s_current = (KilnBehaviour)carrier.AddComponent(typeof(KilnBehaviour));
#endif

        SiblingOrder.MoveToEnd(carrier.transform);
        CoroutineRunner.Adopt(s_current);
    }

    /// <summary>
    /// False for a leftover instance that has been replaced. Such an instance may still receive a message
    /// or two before the engine finishes removing it, and must not report anything twice.
    /// </summary>
    private static bool IsCurrent(KilnBehaviour instance) => s_current == instance;

    private void Start()
    {
        if (!IsCurrent(this))
            return;

        SiblingOrder.MoveToEnd(transform);

        // A replacement instance starts too, but the game only has one first frame.
        if (s_firstFrameReported)
            return;
        s_firstFrameReported = true;

        EngineConnector.Host.FirstFrame();
    }

    private void Update()
    {
        if (!IsCurrent(this))
            return;

        // Frames are still being produced, so if a quit was requested it has since been cancelled.
        s_quitRequested = false;

        // New root objects are added after ours, so the last place has to be reclaimed every frame.
        SiblingOrder.MoveToEnd(transform);

        SceneWatcher.Tick();
        EngineConnector.Host.Update();
    }

    private void FixedUpdate()
    {
        if (IsCurrent(this))
            EngineConnector.Host.FixedUpdate();
    }

    private void LateUpdate()
    {
        if (IsCurrent(this))
            EngineConnector.Host.LateUpdate();
    }

    private void OnGUI()
    {
        if (IsCurrent(this))
            EngineConnector.Host.Gui();
    }

    private void OnApplicationQuit()
    {
        if (!IsCurrent(this))
            return;

        // Only a request at this point: the game can still call it off. Whether it did shows in what
        // comes next, another frame or our own destruction.
        s_quitRequested = true;
        EngineConnector.Host.Quitting();
    }

    private void OnDestroy()
    {
        if (!IsCurrent(this))
            return;

        // The engine still considers this instance alive while the message runs, so let go of it by hand.
        s_current = null;

        if (s_quitRequested)
        {
            // Destroyed with a quit pending and no frame in between: the game really is closing.
            s_closed = true;
            EngineConnector.Host.Quit();
            return;
        }

        // The game removed our object, typically by sweeping up everything it could find. Coroutines that
        // were running on it are gone with it; everything else carries on from a fresh instance.
        EnsureExists();
    }
}
