using System;
using Kiln.Hosting;

namespace Kiln.Native;

/// <summary>
/// The one place inline hooks are installed from managed code. Everything that redirects a native
/// function - <see cref="NativeHook{T}"/>, the Il2Cpp interop layer, Kiln's own fixes - comes through here.
/// </summary>
internal static class NativeDetours
{
    /// <summary>
    /// Redirects <paramref name="target"/> to <paramref name="detour"/>. Returns the trampoline that
    /// still runs the original code.
    /// </summary>
    internal static IntPtr Attach(IntPtr target, IntPtr detour)
    {
        if (target == IntPtr.Zero)
            throw new ArgumentException("Cannot hook a null address.", nameof(target));
        if (detour == IntPtr.Zero)
            throw new ArgumentException("Cannot redirect to a null address.", nameof(detour));

        return NativeBridge.HookAttach(target, detour);
    }

    internal static void Detach(IntPtr target, IntPtr detour)
    {
        if (target != IntPtr.Zero)
            NativeBridge.HookDetach(target, detour);
    }
}
