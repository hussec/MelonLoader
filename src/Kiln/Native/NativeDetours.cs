using System;
using Kiln.Hosting;
#if NET6_0_OR_GREATER
using Kiln.Runtime;
#if WINDOWS
using System.Collections.Generic;
#endif
#endif

namespace Kiln.Native;

/// <summary>
/// The one place inline hooks are installed from managed code. Everything that redirects a native
/// function - <see cref="NativeHook{T}"/>, the Il2Cpp interop layer, Kiln's own fixes - comes through here.
/// </summary>
internal static class NativeDetours
{
#if NET6_0_OR_GREATER && WINDOWS
    // Where a hook was given a stand-in for the detour it asked for, by target, so that detaching
    // with the address the caller knows still takes the right hook off.
    private static readonly Dictionary<IntPtr, IntPtr> StandIns = new();
#endif

    /// <summary>
    /// Redirects <paramref name="target"/> to <paramref name="detour"/>. Returns the trampoline that
    /// still runs the original code.
    /// </summary>
    internal static IntPtr Attach(IntPtr target, IntPtr detour)
    {
        Require(target, detour);

#if NET6_0_OR_GREATER && WINDOWS
        // Wine does not implement the process snapshots the check is built on.
        if (!Platform.IsWine)
        {
            var requested = detour;
            detour = DelegateFixer.Verify(requested);
            if (detour != requested)
            {
                lock (StandIns)
                    StandIns[target] = detour;
            }
        }
#endif

        return AttachTrusted(target, detour, "hook requested by an addon");
    }

    /// <summary>
    /// The same, for callers that built the detour themselves from a delegate and so have no need of
    /// the check <see cref="Attach"/> makes on addresses of unknown origin.
    /// </summary>
    internal static IntPtr AttachTrusted(IntPtr target, IntPtr detour, string description)
    {
        Require(target, detour);

        var trampoline = NativeBridge.HookAttach(target, detour);
#if NET6_0_OR_GREATER
        NativeStackWalk.Track(target, description);
#endif
        return trampoline;
    }

    internal static void Detach(IntPtr target, IntPtr detour)
    {
        if (target == IntPtr.Zero)
            return;

#if NET6_0_OR_GREATER && WINDOWS
        lock (StandIns)
        {
            if (StandIns.Remove(target, out var standIn))
                detour = standIn;
        }
#endif

        NativeBridge.HookDetach(target, detour);
#if NET6_0_OR_GREATER
        NativeStackWalk.Forget(target);
#endif
    }

    private static void Require(IntPtr target, IntPtr detour)
    {
        if (target == IntPtr.Zero)
            throw new ArgumentException("Cannot hook a null address.", nameof(target));
        if (detour == IntPtr.Zero)
            throw new ArgumentException("Cannot redirect to a null address.", nameof(detour));
    }
}
