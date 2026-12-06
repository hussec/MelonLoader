using System;
using System.Collections;

namespace Kiln.Components;

// Kiln keeps the parts that depend on a particular engine or toolchain in separate assemblies under
// Kiln/Dependencies and loads only the one that fits the game. These are the shapes they plug into.

/// <summary>Marks the class in a component assembly that Kiln should instantiate.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class KilnComponentAttribute : Attribute
{
    public Type Type { get; }

    public KilnComponentAttribute(Type type) => Type = type;
}

/// <summary>Builds the managed interop assemblies an Il2Cpp game needs before mods can reference its types.</summary>
public interface IInteropGenerator
{
    /// <summary>Makes sure up-to-date assemblies exist in <see cref="Paths.InteropAssembliesDirectory"/>. False on failure.</summary>
    bool Run();
}

/// <summary>What the engine module reports back to Kiln. Implemented by the core.</summary>
public interface IEngineHost
{
    void FirstFrame();
    void SceneLoaded(int buildIndex, string sceneName);
    void SceneReady(int buildIndex, string sceneName);
    void SceneUnloaded(int buildIndex, string sceneName);
    void Update();
    void FixedUpdate();
    void LateUpdate();
    void Gui();

    /// <summary>The game asked to quit; this may still be cancelled.</summary>
    void Quitting();

    /// <summary>The game is closing for certain.</summary>
    void Quit();
}

/// <summary>What Kiln asks of the running engine. Implemented by the engine module.</summary>
public interface IEngineBridge
{
    /// <summary>Starts a coroutine on Kiln's own behaviour and returns a token that can stop it.</summary>
    object StartCoroutine(IEnumerator routine);

    void StopCoroutine(object token);

    /// <summary>Writes to the engine's own log (Player.log), not Kiln's.</summary>
    void WriteEngineLog(string message);
}

/// <summary>The entry point of an engine module.</summary>
public interface IEngineConnector
{
    /// <summary>Hooks into the engine and begins forwarding its events to <paramref name="host"/>.</summary>
    IEngineBridge Connect(IEngineHost host);
}

/// <summary>
/// An optional add-on to Kiln itself, loaded from the <c>Extensions</c> folder beside Kiln.dll before any
/// plugin. Compatibility layers for other loaders' mods are extensions.
/// </summary>
public interface IKilnExtension
{
    /// <summary>Called once, before the Plugins folder is scanned.</summary>
    void Attach();
}
