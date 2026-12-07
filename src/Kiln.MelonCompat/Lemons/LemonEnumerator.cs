using System.Collections;
using System.Collections.Generic;

namespace MelonLoader;

/// <summary>
/// Enumerates a snapshot of a list, so the source may change while it is being walked.
/// </summary>
public class LemonEnumerator<T> : IEnumerator<T>, IEnumerable<T>
{
    private T[] _snapshot;
    private int _next;

    public LemonEnumerator(T[] lemons)
        => _snapshot = (T[])lemons.Clone();

    public LemonEnumerator(IList<T> lemons)
    {
        _snapshot = new T[lemons.Count];
        lemons.CopyTo(_snapshot, 0);
    }

    public T Current { get; private set; }
    object IEnumerator.Current => Current;

    private bool AtEnd => _snapshot == null || _next >= _snapshot.Length;

    /// <summary>Looks at the next element without advancing.</summary>
    public bool Peek(out T next)
    {
        if (AtEnd)
        {
            next = Current;
            return false;
        }

        next = _snapshot[_next];
        return true;
    }

    public bool MoveNext()
    {
        if (AtEnd)
            return false;

        Current = _snapshot[_next++];
        return true;
    }

    public void Reset()
    {
        _next = 0;
        Current = default;
    }

    public IEnumerator<T> GetEnumerator() => this;
    IEnumerator IEnumerable.GetEnumerator() => this;

    public void Dispose()
    {
        Reset();
        _snapshot = null;
    }
}
