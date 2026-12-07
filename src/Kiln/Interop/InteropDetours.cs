#if NET6_0_OR_GREATER
using System;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.Injection;
using Kiln.Native;
using Kiln.Runtime;

namespace Kiln.Interop;

/// <summary>
/// Lets Il2CppInterop place its hooks through Kiln's own hooking backend, so that everything
/// redirecting native code in the process goes through one mechanism and cannot trip over another.
/// </summary>
internal sealed class InteropDetours : IDetourProvider
{
    public IDetour Create<TDelegate>(nint original, TDelegate target) where TDelegate : Delegate
        => new Redirect(original, target);

    private sealed class Redirect : IDetour
    {
        private readonly Delegate _callback;

        // What the native entry point was made from. Holding it here is what keeps the entry point alive.
        private Delegate _holder;

        public Redirect(nint target, Delegate callback)
        {
            Target = target;
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));

            // The interface suggests hooks are created first and applied later, but the library
            // asks for the trampoline in between. So the hook has to exist from the start.
            Apply();
        }

        public nint Target { get; }

        public nint Detour { get; private set; }

        public nint OriginalTrampoline { get; private set; }

        public void Apply()
        {
            if (Detour != IntPtr.Zero)
                return;

            var entry = DelegateFixer.PointerFor(_callback, out _holder);
            OriginalTrampoline = NativeDetours.AttachTrusted(Target, entry, "Il2CppInterop hook");
            Detour = entry;
        }

        public T GenerateTrampoline<T>() where T : Delegate
            => OriginalTrampoline == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(OriginalTrampoline);

        public void Dispose()
        {
            if (Detour == IntPtr.Zero)
                return;

            NativeDetours.Detach(Target, Detour);
            Detour = IntPtr.Zero;
            OriginalTrampoline = IntPtr.Zero;
            _holder = null;
        }
    }
}
#endif
