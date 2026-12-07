using System;
using System.Collections.Generic;
using System.Reflection;
using Kiln.MelonCompat;

namespace MelonLoader;

/// <summary>
/// A prioritised event from the MelonLoader API. Subscribers with a lower priority value run first;
/// a subscriber that throws is reported and does not stop the others.
/// </summary>
public abstract class MelonEventBase<T> where T : Delegate
{
    private readonly List<MelonEventSubscriber> _subscribers = new List<MelonEventSubscriber>();
    private MelonEventSubscriber[] _snapshot = new MelonEventSubscriber[0];

    /// <summary>True for events that fire once and then refuse further use, such as start-up moments.</summary>
    public readonly bool oneTimeUse;

    /// <summary>True once a one-time event has fired. Mods test this to learn whether a moment has passed.</summary>
    public bool Disposed { get; private set; }

    public MelonEventBase(bool oneTimeUse = false)
    {
        this.oneTimeUse = oneTimeUse;
    }

    public class MelonEventSubscriber
    {
        public T del;
        public bool unsubscribeOnFirstInvocation;
        public int priority;
        public MelonAssembly melonAssembly;
    }

    public MelonEventSubscriber[] GetSubscribers()
    {
        var current = _snapshot;
        var copy = new MelonEventSubscriber[current.Length];
        for (int i = 0; i < current.Length; i++)
        {
            copy[i] = new MelonEventSubscriber
            {
                del = current[i].del,
                unsubscribeOnFirstInvocation = current[i].unsubscribeOnFirstInvocation,
                priority = current[i].priority,
                melonAssembly = current[i].melonAssembly,
            };
        }
        return copy;
    }

    public bool CheckIfSubscribed(MethodInfo method, object obj = null)
    {
        lock (_subscribers)
            return _subscribers.Exists(s => s.del.Method == method && (obj == null || s.del.Target == obj));
    }

    public void Subscribe(T action, int priority = 0, bool unsubscribeOnFirstInvocation = false)
    {
        if (Disposed || action == null)
            return;

        lock (_subscribers)
        {
            // A multicast delegate is taken apart so each target can be removed on its own later.
            foreach (var single in action.GetInvocationList())
            {
                if (_subscribers.Exists(s => s.del.Method == single.Method && s.del.Target == single.Target))
                    continue;

                var subscriber = new MelonEventSubscriber
                {
                    del = (T)single,
                    priority = priority,
                    unsubscribeOnFirstInvocation = unsubscribeOnFirstInvocation,
                    melonAssembly = MelonAssembly.GetMelonAssemblyOfMember(single.Method, single.Target),
                };

                // When the owning mod is unloaded its handlers go with it.
                var owner = subscriber.melonAssembly;
                if (owner != null)
                    owner.OnUnregister.Subscribe(() => Unsubscribe(subscriber.del), 0, true);

                int index = _subscribers.Count;
                while (index > 0 && _subscribers[index - 1].priority > priority)
                    index--;
                _subscribers.Insert(index, subscriber);
            }

            _snapshot = _subscribers.ToArray();
        }
    }

    public void Unsubscribe(T action)
    {
        if (action == null)
            return;

        foreach (var single in action.GetInvocationList())
            Unsubscribe(single.Method, single.Target);
    }

    public void Unsubscribe(MethodInfo method, object obj = null)
    {
        if (Disposed || method == null)
            return;

        lock (_subscribers)
        {
            if (method.IsStatic)
                obj = null;

            if (_subscribers.RemoveAll(s => s.del.Method == method && (obj == null || s.del.Target == obj)) > 0)
                _snapshot = _subscribers.ToArray();
        }
    }

    public void UnsubscribeAll()
    {
        lock (_subscribers)
        {
            _subscribers.Clear();
            _snapshot = new MelonEventSubscriber[0];
        }
    }

    protected void Invoke(Action<T> delegateInvoker)
    {
        if (Disposed)
            return;

        var targets = _snapshot;
        foreach (var subscriber in targets)
        {
            try
            {
                delegateInvoker(subscriber.del);
            }
            catch (Exception failure)
            {
                Faults.Report(subscriber.del, failure);
            }

            if (subscriber.unsubscribeOnFirstInvocation)
                Unsubscribe(subscriber.del);
        }

        if (oneTimeUse)
            Dispose();
    }

    public void Dispose()
    {
        UnsubscribeAll();
        Disposed = true;
    }
}

public class MelonEvent : MelonEventBase<LemonAction>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke() => Invoke(handler => handler());
}

public class MelonEvent<T1> : MelonEventBase<LemonAction<T1>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1) => Invoke(handler => handler(arg1));
}

public class MelonEvent<T1, T2> : MelonEventBase<LemonAction<T1, T2>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2) => Invoke(handler => handler(arg1, arg2));
}

public class MelonEvent<T1, T2, T3> : MelonEventBase<LemonAction<T1, T2, T3>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3) => Invoke(handler => handler(arg1, arg2, arg3));
}

public class MelonEvent<T1, T2, T3, T4> : MelonEventBase<LemonAction<T1, T2, T3, T4>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3, T4 arg4) => Invoke(handler => handler(arg1, arg2, arg3, arg4));
}

public class MelonEvent<T1, T2, T3, T4, T5> : MelonEventBase<LemonAction<T1, T2, T3, T4, T5>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) => Invoke(handler => handler(arg1, arg2, arg3, arg4, arg5));
}

public class MelonEvent<T1, T2, T3, T4, T5, T6> : MelonEventBase<LemonAction<T1, T2, T3, T4, T5, T6>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6) => Invoke(handler => handler(arg1, arg2, arg3, arg4, arg5, arg6));
}

public class MelonEvent<T1, T2, T3, T4, T5, T6, T7> : MelonEventBase<LemonAction<T1, T2, T3, T4, T5, T6, T7>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7) => Invoke(handler => handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7));
}

public class MelonEvent<T1, T2, T3, T4, T5, T6, T7, T8> : MelonEventBase<LemonAction<T1, T2, T3, T4, T5, T6, T7, T8>>
{
    public MelonEvent(bool oneTimeUse = false) : base(oneTimeUse) { }

    public void Invoke(T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8) => Invoke(handler => handler(arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8));
}
