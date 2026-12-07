using System;
using System.Collections;
using System.Collections.Generic;
using Kiln.Logging;
using UnityEngine;

namespace Kiln.Engine;

/// <summary>
/// Runs coroutines on Kiln's behaviour for code that has no MonoBehaviour of its own. Like everything
/// that touches the engine, this is for the main thread only.
/// </summary>
/// <remarks>
/// The token handed back is the engine's own Coroutine object whenever the coroutine could be started on
/// the spot. Besides stopping it, a caller can therefore yield the token from another coroutine to wait
/// for this one, exactly as with MonoBehaviour.StartCoroutine.
/// </remarks>
internal static class CoroutineRunner
{
    /// <summary>
    /// Stands in for a coroutine that had no behaviour to run on when it was requested. The caller keeps
    /// it as the token, so it has to go on working after the coroutine has finally been started.
    /// </summary>
    private sealed class Ticket
    {
        public readonly IEnumerator Routine;
        public Coroutine Handle;

        public Ticket(IEnumerator routine) => Routine = routine;
    }

    private static readonly List<Ticket> Waiting = new List<Ticket>();
    private static KilnBehaviour s_runner;

    internal static object Start(IEnumerator routine)
    {
        if (routine == null)
            throw new ArgumentNullException(nameof(routine));

        // Unity's null test: a behaviour the game has just destroyed is as good as none.
        if (s_runner != null)
            return Launch(routine, s_runner);

        // The behaviour does not exist yet, or is being replaced. Either way one is on its way.
        var ticket = new Ticket(routine);
        Waiting.Add(ticket);
        return ticket;
    }

    internal static void Stop(object token)
    {
        switch (token)
        {
            case Coroutine handle:
                Halt(handle);
                break;

            case Ticket ticket:
                if (!Waiting.Remove(ticket))
                    Halt(ticket.Handle);
                break;
        }
    }

    /// <summary>Makes <paramref name="runner"/> the behaviour coroutines run on and starts whatever was waiting for one.</summary>
    internal static void Adopt(KilnBehaviour runner)
    {
        s_runner = runner;

        var queued = Waiting.ToArray();
        Waiting.Clear();

        foreach (var ticket in queued)
        {
            // One coroutine the engine refuses must not strand the ones queued behind it.
            try
            {
                ticket.Handle = Launch(ticket.Routine, runner);
            }
            catch (Exception failure)
            {
                Log.Core.Error("A waiting coroutine could not be started:", failure);
            }
        }
    }

    private static Coroutine Launch(IEnumerator routine, KilnBehaviour runner)
    {
#if IL2CPP
        // The game's runtime cannot step a managed enumerator; it needs an object of its own kind.
        return runner.StartCoroutine(new Il2CppSystem.Collections.IEnumerator(new Il2CppRoutine(routine).Pointer));
#else
        return runner.StartCoroutine(new GuardedRoutine(routine));
#endif
    }

    private static void Halt(Coroutine handle)
    {
        // A coroutine ends with the behaviour that ran it, so while no behaviour is alive there is
        // nothing left to stop.
        if (handle != null && s_runner != null)
            s_runner.StopCoroutine(handle);
    }
}
