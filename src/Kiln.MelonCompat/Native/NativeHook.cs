using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Kiln.Native;

namespace MelonLoader.NativeUtils;

/// <summary>
/// An inline hook on a native function, installed through Kiln's detour engine.
/// </summary>
/// <remarks>
/// Same contract as MelonLoader's: set <see cref="Target"/> and <see cref="Detour"/>, call
/// <see cref="Attach"/>, and call the original through <see cref="Trampoline"/>.
/// </remarks>
public class NativeHook<T> where T : Delegate
{
    // A trampoline delegate must outlive any native code that might still be running through it.
    private static readonly List<Delegate> KeptAlive = new List<Delegate>();

    private IntPtr _target;
    private IntPtr _detour;

    public IntPtr Target
    {
        get => _target;
        set => _target = value != IntPtr.Zero ? value : throw new ArgumentNullException(nameof(value));
    }

    public IntPtr Detour
    {
        get => _detour;
        set => _detour = value != IntPtr.Zero ? value : throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Calls the function as it was before the hook. Null until attached.</summary>
    public T Trampoline { get; private set; }

    public IntPtr TrampolineHandle { get; private set; }

    public bool IsHooked { get; private set; }

    public NativeHook() { }

    public NativeHook(IntPtr target, IntPtr detour)
    {
        if (target == IntPtr.Zero)
            throw new ArgumentNullException(nameof(target));
        if (detour == IntPtr.Zero)
            throw new ArgumentNullException(nameof(detour));

        _target = target;
        _detour = detour;
    }

    public void Attach()
    {
        if (IsHooked)
            return;

        if (_detour == IntPtr.Zero)
            throw new NullReferenceException("The NativeHook's detour has not been set!");
        if (_target == IntPtr.Zero)
            throw new NullReferenceException("The NativeHook's target has not been set!");

        TrampolineHandle = NativeDetours.Attach(_target, _detour);
        Trampoline = (T)Marshal.GetDelegateForFunctionPointer(TrampolineHandle, typeof(T));

        lock (KeptAlive)
            KeptAlive.Add(Trampoline);
        IsHooked = true;
    }

    public void Detach()
    {
        if (!IsHooked)
            return;

        NativeDetours.Detach(_target, _detour);
        IsHooked = false;

        lock (KeptAlive)
            KeptAlive.Remove(Trampoline);
    }
}
