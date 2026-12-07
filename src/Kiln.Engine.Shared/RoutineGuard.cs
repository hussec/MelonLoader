using System;
using System.Collections;
using System.Diagnostics;
using Kiln.Logging;
using Kiln.Modding;

namespace Kiln.Engine;

/// <summary>
/// Steps a coroutine on the engine's behalf. Left to itself, the engine reports a coroutine's exception
/// in its own log, if anywhere; this makes sure it lands in Kiln's log, under the name of the addon
/// responsible, and that the coroutine ends there instead of being stepped again in a broken state.
/// </summary>
internal static class RoutineGuard
{
    /// <summary>Advances <paramref name="routine"/> by one step. False once it has finished or failed.</summary>
    internal static bool Step(IEnumerator routine)
    {
        try
        {
            return routine.MoveNext();
        }
        catch (Exception failure)
        {
            OwnerOf(routine, failure).Error("A coroutine threw an exception and has been stopped.", failure);
            return false;
        }
    }

    private static Logger OwnerOf(IEnumerator routine, Exception failure)
    {
        // The state machine the compiler builds for a coroutine lives in the assembly that declared it.
        var addon = AddonRegistry.FirstIn(routine.GetType().Assembly);

        // A hand-made or library enumerator tells us nothing, but then the addon's code is on the stack.
        var frames = addon == null ? new StackTrace(failure).GetFrames() : null;
        if (frames != null)
        {
            foreach (var frame in frames)
            {
                addon = AddonRegistry.FirstIn(frame.GetMethod()?.DeclaringType?.Assembly);
                if (addon != null)
                    break;
            }
        }

        return addon != null ? addon.Log : Log.Core;
    }
}
