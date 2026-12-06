using System;
using System.Collections.Generic;
using Kiln.Events;

namespace Kiln.Tests;

internal static class SignalTests
{
    internal static void Run()
    {
        Check.Section("Signal");

        var order = new List<string>();
        var signal = new Signal();
        signal.Subscribe(() => order.Add("normal-1"));
        signal.Subscribe(() => order.Add("late"), 50);
        signal.Subscribe(() => order.Add("early"), -50);
        signal.Subscribe(() => order.Add("normal-2"));
        signal.Raise();
        Check.Equal("early,normal-1,normal-2,late", string.Join(",", order), "handlers run by priority, then in the order they subscribed");

        order.Clear();
        var isolated = new Signal();
        isolated.Subscribe(() => order.Add("before"));
        isolated.Subscribe(() => throw new InvalidOperationException("deliberate test failure"));
        isolated.Subscribe(() => order.Add("after"));
        isolated.Raise();
        Check.Equal("before,after", string.Join(",", order), "a throwing handler does not stop the others");

        var count = 0;
        var selfRemoving = new Signal();
        Action once = null;
        once = () => { count++; selfRemoving.Unsubscribe(once); };
        selfRemoving.Subscribe(once);
        selfRemoving.Raise();
        selfRemoving.Raise();
        Check.Equal(1, count, "a handler can unsubscribe itself while running");

        var fired = 0;
        var single = new Signal(fireOnce: true);
        single.Subscribe(() => fired++);
        single.Raise();
        single.Raise();
        single.Subscribe(() => fired += 100);
        single.Raise();
        Check.Equal(1, fired, "a fire-once signal runs its handlers exactly once and ignores late subscribers");
        Check.That(single.HasFired, "HasFired reports it");

        var sum = 0;
        var typed = new Signal<int, string>();
        typed.Subscribe((number, text) => sum += number + text.Length);
        typed.Raise(40, "ab");
        Check.Equal(42, sum, "arguments reach typed handlers");

        Check.Throws<ArgumentNullException>(() => signal.Subscribe(null), "subscribing null is rejected");
    }
}
