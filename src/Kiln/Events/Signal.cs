using System;
using System.Collections.Generic;
using Kiln.Logging;

namespace Kiln.Events;

/// <summary>
/// Shared machinery for Kiln's events: subscribers run in priority order (lowest first), a failing
/// subscriber is reported and skipped rather than stopping the rest, and subscribing or unsubscribing
/// from inside a handler is safe.
/// </summary>
public abstract class SignalBase<THandler> where THandler : class
{
    private sealed class Slot
    {
        public THandler Handler;
        public int Priority;
    }

    private readonly object _gate = new object();
    private readonly bool _fireOnce;
    private List<Slot> _slots = new List<Slot>();
    private Slot[] _snapshot = new Slot[0];
    private bool _spent;

    /// <param name="fireOnce">
    /// For moments that happen exactly once per session. After the first raise the subscriber list is
    /// dropped so late subscriptions do not pile up waiting for something that will never recur.
    /// </param>
    protected SignalBase(bool fireOnce)
    {
        _fireOnce = fireOnce;
    }

    /// <summary>True once a fire-once signal has been raised.</summary>
    public bool HasFired => _spent;

    /// <summary>Adds a handler. Lower <paramref name="priority"/> values run earlier; ties run in the order they subscribed.</summary>
    public void Subscribe(THandler handler, int priority = 0)
    {
        if (handler == null)
            throw new ArgumentNullException(nameof(handler));

        lock (_gate)
        {
            if (_spent)
                return;

            var slots = new List<Slot>(_slots);
            var slot = new Slot { Handler = handler, Priority = priority };

            var index = slots.Count;
            while (index > 0 && slots[index - 1].Priority > priority)
                index--;
            slots.Insert(index, slot);

            _slots = slots;
            _snapshot = slots.ToArray();
        }
    }

    public void Unsubscribe(THandler handler)
    {
        if (handler == null)
            return;

        lock (_gate)
        {
            var slots = new List<Slot>(_slots);
            var removed = slots.RemoveAll(slot => Equals(slot.Handler, handler));
            if (removed == 0)
                return;

            _slots = slots;
            _snapshot = slots.ToArray();
        }
    }

    /// <summary>Runs <paramref name="call"/> for each subscriber, isolating failures.</summary>
    protected void Dispatch(Action<THandler> call)
    {
        Slot[] targets;
        lock (_gate)
        {
            if (_spent)
                return;

            targets = _snapshot;
            if (_fireOnce)
            {
                _spent = true;
                _slots = new List<Slot>();
                _snapshot = new Slot[0];
            }
        }

        for (var i = 0; i < targets.Length; i++)
        {
            var handler = targets[i].Handler;
            try
            {
                call(handler);
            }
            catch (Exception failure)
            {
                Report(handler, failure);
            }
        }
    }

    private static void Report(THandler handler, Exception failure)
    {
        var method = (handler as Delegate)?.Method;
        var owner = method?.DeclaringType;
        var logger = owner == null ? Log.Core : Log.For(owner.Assembly);
        var where = owner == null ? "an event handler" : owner.FullName + "." + method.Name;
        logger.Error("Unhandled exception in " + where + ":", failure);
    }
}

/// <summary>An event with no arguments.</summary>
public sealed class Signal : SignalBase<Action>
{
    public Signal(bool fireOnce = false) : base(fireOnce) { }

    internal void Raise() => Dispatch(handler => handler());
}

/// <summary>An event carrying one value.</summary>
public sealed class Signal<T> : SignalBase<Action<T>>
{
    public Signal(bool fireOnce = false) : base(fireOnce) { }

    internal void Raise(T value) => Dispatch(handler => handler(value));
}

/// <summary>An event carrying two values.</summary>
public sealed class Signal<T1, T2> : SignalBase<Action<T1, T2>>
{
    public Signal(bool fireOnce = false) : base(fireOnce) { }

    internal void Raise(T1 first, T2 second) => Dispatch(handler => handler(first, second));
}
