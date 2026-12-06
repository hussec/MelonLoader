using System;
using System.Collections;
using System.Collections.Generic;

namespace Kiln.Engine;

/// <summary>
/// Runs Unity-style coroutines for code that has no MonoBehaviour of its own. They live on an object Kiln
/// keeps alive across scene changes.
/// </summary>
public static class Coroutines
{
    /// <summary>Stands in for a coroutine requested before the engine connection existed.</summary>
    private sealed class Pending
    {
        public IEnumerator Routine;
        public object Token;
        public bool Cancelled;
    }

    private static readonly List<Pending> Waiting = new List<Pending>();

    /// <summary>
    /// Starts <paramref name="routine"/> and returns a token for <see cref="Stop"/>. Safe to call during
    /// start-up: the coroutine simply begins once the engine is reachable.
    /// </summary>
    public static object Start(IEnumerator routine)
    {
        if (routine == null)
            throw new ArgumentNullException(nameof(routine));

        if (EngineLink.IsConnected)
            return EngineLink.Bridge.StartCoroutine(routine);

        var pending = new Pending { Routine = routine };
        lock (Waiting)
            Waiting.Add(pending);
        return pending;
    }

    /// <summary>Stops a coroutine started with <see cref="Start"/>. Unknown or finished tokens are ignored.</summary>
    public static void Stop(object token)
    {
        if (token == null)
            return;

        if (token is Pending pending)
        {
            pending.Cancelled = true;
            if (pending.Token == null)
                return;
            token = pending.Token;
        }

        if (EngineLink.IsConnected)
            EngineLink.Bridge.StopCoroutine(token);
    }

    internal static void Flush()
    {
        Pending[] queued;
        lock (Waiting)
        {
            queued = Waiting.ToArray();
            Waiting.Clear();
        }

        foreach (var pending in queued)
            if (!pending.Cancelled)
                pending.Token = EngineLink.Bridge.StartCoroutine(pending.Routine);
    }
}
