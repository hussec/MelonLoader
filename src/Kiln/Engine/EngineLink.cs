using System;
using System.IO;
using Kiln.Components;
using Kiln.Events;
using Kiln.Logging;

namespace Kiln.Engine;

/// <summary>Kiln's connection to the running engine, made through whichever engine module fits the game.</summary>
internal static class EngineLink
{
    internal static IEngineBridge Bridge { get; private set; }

    internal static bool IsConnected => Bridge != null;

    internal static bool Connect()
    {
        var file = Platform.IsIl2Cpp ? "Kiln.Engine.Il2Cpp.dll" : "Kiln.Engine.Mono.dll";
        var path = Paths.Join(Paths.DependenciesDirectory, "Engine", file);

        var connector = ComponentLoader.Load<IEngineConnector>(path);
        if (connector == null)
            return false;

        try
        {
            Bridge = connector.Connect(new Host());
        }
        catch (Exception failure)
        {
            Log.Core.Error("The engine module failed to connect:", failure);
            return false;
        }

        if (Bridge == null)
        {
            Log.Core.Error("The engine module connected but returned nothing to talk to.");
            return false;
        }

        Log.Core.Debug("Engine module connected: " + file);
        Coroutines.Flush();
        return true;
    }

    /// <summary>Forwards what the engine module reports onto Kiln's events.</summary>
    private sealed class Host : IEngineHost
    {
        public void FirstFrame() => KilnEvents.FirstFrame.Raise();
        public void SceneLoaded(int buildIndex, string sceneName) => KilnEvents.SceneLoaded.Raise(buildIndex, sceneName);
        public void SceneReady(int buildIndex, string sceneName) => KilnEvents.SceneReady.Raise(buildIndex, sceneName);
        public void SceneUnloaded(int buildIndex, string sceneName) => KilnEvents.SceneUnloaded.Raise(buildIndex, sceneName);
        public void Update() => KilnEvents.Update.Raise();
        public void FixedUpdate() => KilnEvents.FixedUpdate.Raise();
        public void LateUpdate() => KilnEvents.LateUpdate.Raise();
        public void Gui() => KilnEvents.Gui.Raise();
        public void Quitting() => KilnEvents.Quitting.Raise();
        public void Quit() => Loader.Shutdown();
    }
}
