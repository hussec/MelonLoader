using System;
using UnityEngine.SceneManagement;

namespace Kiln.Engine;

/// <summary>
/// The methods Harmony runs ahead of the engine's own scene notifications. They sit in a class of their
/// own because their signatures name <see cref="Scene"/>, which engines older than 5.3 do not have:
/// a runtime only resolves that type when this class is first touched, and <see cref="SceneWatcher"/>
/// touches it only once it has found a SceneManager.
/// </summary>
internal static class SceneHooks
{
    // Harmony hands a parameter named __0 the first argument of the patched method.
    //
    // Nothing may escape from either method. An exception thrown here would surface inside the engine's
    // notification and keep the game's own listeners from hearing about the scene.

    internal static void BeforeLoadedNotice(Scene __0)
    {
        try
        {
            SceneWatcher.Arrived(__0.buildIndex, __0.name);
        }
        catch (Exception failure)
        {
            SceneWatcher.ReportHookFailure("load", failure);
        }
    }

    internal static void BeforeUnloadedNotice(Scene __0)
    {
        try
        {
            SceneWatcher.Departed(__0.buildIndex, __0.name);
        }
        catch (Exception failure)
        {
            SceneWatcher.ReportHookFailure("unload", failure);
        }
    }
}
