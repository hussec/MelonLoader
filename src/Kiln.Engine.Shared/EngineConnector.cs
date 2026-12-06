using System;
using Kiln.Components;
using Kiln.Engine;
using Kiln.Logging;
#if IL2CPP
using Il2CppInterop.Runtime.Injection;
#endif

[assembly: KilnComponent(typeof(EngineConnector))]

namespace Kiln.Engine;

/// <summary>
/// Entry point of the engine module. The module is the one part of Kiln compiled against Unity itself;
/// the core loads the build that matches the game's scripting backend and talks to it only through the
/// contracts in <see cref="Kiln.Components"/>.
/// </summary>
internal sealed class EngineConnector : IEngineConnector
{
    /// <summary>Where engine events are reported. Set once, by <see cref="Connect"/>.</summary>
    internal static IEngineHost Host { get; private set; }

    public IEngineBridge Connect(IEngineHost host)
    {
        if (host == null)
            throw new ArgumentNullException(nameof(host));
        if (Host != null)
            throw new InvalidOperationException("The engine module is already connected.");

        Host = host;

        RegisterSettingTypes();

#if IL2CPP
        // The game's runtime can only instantiate, and call into, classes it has been told about.
        ClassInjector.RegisterTypeInIl2Cpp<KilnBehaviour>();
        Il2CppRoutine.Register();

        if (!KilnConfig.Active.Unity.KeepNoisyLogs)
            GameConsoleMute.Apply();
#endif

        // We are called from inside the engine's start-up, before the first scene has finished loading.
        // When scene loads can be observed, the behaviour is created as the first one arrives, which is
        // the earliest moment known to be safe for making objects. Otherwise there is nothing to wait
        // for and it is created straight away.
        if (!SceneWatcher.Install())
        {
            Log.Core.Warn("This engine version gives no way to observe scene changes, so scene events will not be raised. Frame events are unaffected.");
            KilnBehaviour.EnsureExists();
        }

        return new EngineBridge();
    }

    private static void RegisterSettingTypes()
    {
        // Being able to store a Vector3 is a convenience; a problem here must not cost mods their frame events.
        try
        {
            UnityTomlMappers.Register();
        }
        catch (Exception failure)
        {
            Log.Core.Warn("Unity value types cannot be used as settings in this session: " + failure.Message);
        }
    }
}
