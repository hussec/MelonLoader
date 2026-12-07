using System;
using Kiln.Logging;
using UnityEngine;
#if IL2CPP
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
#else
using System.Reflection;
#endif

namespace Kiln.Engine;

/// <summary>
/// Keeps Kiln's object at the very end of the root objects, so that wherever sibling order decides who
/// is served first, the game's own behaviours come before mods hear about the frame.
/// </summary>
/// <remarks>
/// Transform.SetAsLastSibling is reached through a delegate resolved on first use, never called from the
/// frame callback itself. Not every engine version has the method, and code that calls something missing
/// cannot be compiled at all, which would take the whole frame callback down with it. If the method
/// cannot be found, or stops working, Kiln says so a single time and leaves the order alone from then on.
/// </remarks>
internal static class SiblingOrder
{
    private static Action<Transform> s_move;
    private static Transform s_held;
    private static bool s_givenUp;

    /// <summary>Puts <paramref name="transform"/> in last place and makes it the one <see cref="Reassert"/> keeps there.</summary>
    internal static void Hold(Transform transform)
    {
        s_held = transform;
        Reassert();
    }

    /// <summary>Moves the held transform back to the end. Cheap enough to call every frame.</summary>
    internal static void Reassert()
    {
        // A plain reference test: whoever calls this is the behaviour sitting on that very object.
        if (s_givenUp || ReferenceEquals(s_held, null))
            return;

        try
        {
            s_move ??= Resolve();
            s_move(s_held);
        }
        catch (Exception failure)
        {
            s_givenUp = true;
            Log.Core.Warn("Kiln's object could not be kept last among the game's root objects (" + failure.Message
                + "). Mods may be told about a frame before some of the game's own scripts have run.");
        }
    }

#if IL2CPP
    private const string InternalCall = "UnityEngine.Transform::SetAsLastSibling";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void NativeMove(IntPtr transform);

    private static Action<Transform> Resolve()
    {
        // The engine's internal call is preferred: it lives in the player itself and is there however
        // much of the game's managed code was stripped.
        var entry = IL2CPP.il2cpp_resolve_icall(InternalCall);
        if (entry != IntPtr.Zero)
        {
            var move = Marshal.GetDelegateForFunctionPointer<NativeMove>(entry);
            return transform => move(IL2CPP.Il2CppObjectBaseToPtrNotNull(transform));
        }

        // Not every engine version exposes the call under that name. The wrapper generated for the game
        // is the other way in; should that be missing too, the first use fails and is reported above.
        return transform => transform.SetAsLastSibling();
    }
#else
    private static Action<Transform> Resolve()
    {
        var method = typeof(Transform).GetMethod("SetAsLastSibling", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        if (method == null)
            throw new MissingMethodException("Transform", "SetAsLastSibling");

        return (Action<Transform>)Delegate.CreateDelegate(typeof(Action<Transform>), method);
    }
#endif
}
