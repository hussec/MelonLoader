using Kiln;
using Kiln.Modding;

[assembly: Addon(typeof(ExamplePlugin.Example), "Example Plugin", "1.0.0", "Kiln contributors")]
[assembly: LoadPriority(-100)]

namespace ExamplePlugin
{
    /// <summary>
    /// Plugins load before the game starts, from the Plugins folder. Use one when something has to be in
    /// place ahead of the engine or ahead of every mod; otherwise write a mod.
    /// </summary>
    public sealed class Example : KilnPlugin
    {
        public override void OnLoad()
            => Log.Info("Loaded before the game. Launch options seen: " + LaunchArgs.All.Count + ".");

        // The engine does not exist yet at this point: no Unity types here.
        public override void OnPreInitialise() => Log.Info("All plugins are in.");

        public override void OnGameStarting() => Log.Info("The engine is up.");

        public override void OnModsLoading() => Log.Info("Mods are about to load from " + Paths.ModsDirectory + ".");
    }
}
