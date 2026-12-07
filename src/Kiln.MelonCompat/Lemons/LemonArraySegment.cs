using System;
using System.Collections;
using System.Collections.Generic;

namespace MelonLoader;

/// <summary>
/// A window onto part of an array. A class rather than a struct, as in the MelonLoader API.
/// </summary>
public class LemonArraySegment<T> : IList<T>, ICollection<T>, IEnumerable<T>, IEnumerable
{
    public T[] Array { get; private set; }
    public int Offset { get; private set; }
    public int Count { get; private set; }

    public LemonArraySegment(T[] array)
    {
        if (array == null)
            throw new ArgumentNullException(nameof(array));

        Array = array;
        Offset = 0;
        Count = array.Length;
    }

    public LemonArraySegment(T[] array, int offset, int count)
    {
        if (array == null)
            throw new ArgumentNullException(nameof(array));
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (array.Length - offset < count)
            throw new ArgumentException("The offset and count do not fit inside the array.");

        Array = array;
        Offset = offset;
        Count = count;
    }

    public override int GetHashCode()
        => Array == null ? 0 : Array.GetHashCode() ^ Offset ^ Count;

    public override bool Equals(object obj)
        => obj is LemonArraySegment<T> other && Equals(other);

    public bool Equals(LemonArraySegment<T> obj)
        => !ReferenceEquals(obj, null) && obj.Array == Array && obj.Offset == Offset && obj.Count == Count;

    public static bool operator ==(LemonArraySegment<T> a, LemonArraySegment<T> b)
        => ReferenceEquals(a, null) ? ReferenceEquals(b, null) : a.Equals(b);

    public static bool operator !=(LemonArraySegment<T> a, LemonArraySegment<T> b)
        => !(a == b);

    private int IndexOfItem(T item)
    {
        int index = System.Array.IndexOf(Array, item, Offset, Count);
        return index < 0 ? -1 : index - Offset;
    }

    T IList<T>.this[int index]
    {
        get
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Array[Offset + index];
        }
        set
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            Array[Offset + index] = value;
        }
    }

    int IList<T>.IndexOf(T item) => IndexOfItem(item);
    void IList<T>.Insert(int index, T item) => throw new NotSupportedException();
    void IList<T>.RemoveAt(int index) => throw new NotSupportedException();

    // The segment cannot grow or shrink, which is what read-only means for a collection.
    bool ICollection<T>.IsReadOnly => true;
    void ICollection<T>.Add(T item) => throw new NotSupportedException();
    void ICollection<T>.Clear() => throw new NotSupportedException();
    bool ICollection<T>.Contains(T item) => IndexOfItem(item) >= 0;
    void ICollection<T>.CopyTo(T[] array, int arrayIndex) => System.Array.Copy(Array, Offset, array, arrayIndex, Count);
    bool ICollection<T>.Remove(T item) => throw new NotSupportedException();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => Walk();
    IEnumerator IEnumerable.GetEnumerator() => Walk();

    private IEnumerator<T> Walk()
    {
        for (int i = 0; i < Count; i++)
            yield return Array[Offset + i];
    }
}
