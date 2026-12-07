using System.Collections;

namespace Kiln.Engine;

/// <summary>
/// The enumerator the engine is actually given in place of a mod's own. It changes nothing about how
/// the coroutine runs; it only routes every step through <see cref="RoutineGuard"/>.
/// </summary>
internal sealed class GuardedRoutine : IEnumerator
{
    private readonly IEnumerator _inner;

    internal GuardedRoutine(IEnumerator inner) => _inner = inner;

    public object Current
    {
        get
        {
            // The engine steps a yielded enumerator itself, as a coroutine within the coroutine, so that
            // one needs the same protection. Everything else is the engine's business and passes through.
            var yielded = _inner.Current;
            return yielded is IEnumerator nested ? new GuardedRoutine(nested) : yielded;
        }
    }

    public bool MoveNext() => RoutineGuard.Step(_inner);

    public void Reset() => _inner.Reset();
}
