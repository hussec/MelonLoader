using System;
using System.Collections;
using Il2CppInterop.Runtime.Injection;

namespace Kiln.Engine;

/// <summary>
/// A managed enumerator dressed as an Il2Cpp one. The game's runtime can only drive coroutines through
/// its own IEnumerator interface, so this class is registered with it as an implementation of that
/// interface and forwards each call to the managed enumerator it carries.
/// </summary>
internal sealed class Il2CppRoutine : Il2CppSystem.Object
{
    private readonly IEnumerator _inner;

    internal static void Register()
        => ClassInjector.RegisterTypeInIl2Cpp<Il2CppRoutine>(new RegisterTypeOptions
        {
            Interfaces = new[] { typeof(Il2CppSystem.Collections.IEnumerator) },
        });

    // Used by the interop layer when it meets an instance coming from the native side.
    public Il2CppRoutine(IntPtr pointer) : base(pointer) { }

    internal Il2CppRoutine(IEnumerator inner) : base(ClassInjector.DerivedConstructorPointer<Il2CppRoutine>())
    {
        ClassInjector.DerivedConstructorBody(this);
        _inner = inner;
    }

    // The three members below are the Il2Cpp interface. They are matched to it by name, so they keep
    // exactly these names and stay public.

    public Il2CppSystem.Object Current
    {
        get
        {
            switch (_inner.Current)
            {
                // The engine steps a yielded enumerator as a coroutine within the coroutine, so it has
                // to be one the engine can drive as well.
                case IEnumerator nested:
                    return new Il2CppRoutine(nested);

                // Wait instructions, async operations, other coroutines: already the engine's own kind.
                case Il2CppSystem.Object native:
                    return native;

                // Anything else (null, or a managed value as in "yield return 0") means nothing to the
                // engine. Handing it nothing gives the usual result of such a yield: wait one frame.
                default:
                    return null;
            }
        }
    }

    public bool MoveNext() => RoutineGuard.Step(_inner);

    public void Reset() => _inner.Reset();
}
