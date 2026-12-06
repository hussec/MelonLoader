using System;
using System.Collections;
using Kiln.Components;
using Kiln.Logging;

namespace Kiln.Engine;

/// <summary>What the core holds on to after connecting: its way of asking things of the engine.</summary>
internal sealed class EngineBridge : IEngineBridge
{
    public object StartCoroutine(IEnumerator routine) => CoroutineRunner.Start(routine);

    public void StopCoroutine(object token) => CoroutineRunner.Stop(token);

    public void WriteEngineLog(string message)
    {
        // The core writes here in the middle of its start-up sequence. A line missing from the player
        // log is not worth interrupting that for.
        try
        {
            UnityEngine.Debug.Log(message);
        }
        catch (Exception failure)
        {
            Log.Core.Debug("Could not write to the engine's log: " + failure.Message);
        }
    }
}
