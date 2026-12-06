using System;
using System.Runtime.InteropServices;

namespace Kiln.Native;

/// <summary>
/// An inline hook on a native function.
/// <code>
/// [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
/// delegate int AddFn(int a, int b);
///
/// var hook = new NativeHook&lt;AddFn&gt;(address, (a, b) => hook.Original(a, b) + 1);
/// hook.Attach();
/// </code>
/// The hook keeps its detour delegate alive for as long as the hook object itself is reachable,
/// so hold on to the hook (a static field is the usual place).
/// </summary>
public sealed class NativeHook<T> where T : Delegate
{
    private IntPtr _detourPointer;
    private IntPtr _trampoline;

    public NativeHook(IntPtr target, T detour)
    {
        if (target == IntPtr.Zero)
            throw new ArgumentException("A hook needs a target address.", nameof(target));

        Target = target;
        Detour = detour ?? throw new ArgumentNullException(nameof(detour));
    }

    /// <summary>Address of the function being hooked.</summary>
    public IntPtr Target { get; }

    /// <summary>The replacement.</summary>
    public T Detour { get; }

    /// <summary>Calls the original function. Only available while the hook is attached.</summary>
    public T Original { get; private set; }

    public bool IsAttached => _trampoline != IntPtr.Zero;

    public void Attach()
    {
        if (IsAttached)
            return;

        _detourPointer = Marshal.GetFunctionPointerForDelegate(Detour);
        _trampoline = NativeDetours.Attach(Target, _detourPointer);
        Original = (T)Marshal.GetDelegateForFunctionPointer(_trampoline, typeof(T));
    }

    public void Detach()
    {
        if (!IsAttached)
            return;

        NativeDetours.Detach(Target, _detourPointer);
        _trampoline = IntPtr.Zero;
        _detourPointer = IntPtr.Zero;
        Original = null;
    }
}
