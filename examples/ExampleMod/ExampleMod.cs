using System.Collections;
using Kiln;
using Kiln.Engine;
using Kiln.Events;
using Kiln.Game;
using Kiln.Modding;
using Kiln.Settings;

// One [Addon] line per mod class is all Kiln needs to find it.
[assembly: Addon(typeof(ExampleMod.Example), "Example Mod", "1.0.0", "Kiln contributors", Link = "https://example.invalid/example-mod")]
[assembly: AddonColour("#46C46E")]

namespace ExampleMod
{
    /// <summary>
    /// A tour of what a Kiln mod can do. Drop the built ExampleMod.dll into a game's Mods folder.
    /// </summary>
    public sealed class Example : KilnMod
    {
        private Setting<bool> _greet;
        private Setting<int> _ticks;
        private int _frames;

        /// <summary>How many frames the mod has seen. Exists so the tests can observe it.</summary>
        public int FramesSeen => _frames;

        public override void OnLoad()
        {
            // Settings land in UserData/KilnSettings.cfg under [ExampleMod] and can be edited while the game runs.
            var settings = KilnSettings.Group("ExampleMod", "Example Mod");
            _greet = settings.Add("Greet", true, description: "Say hello when a scene loads.");
            _ticks = settings.Add("Ticks", 3, description: "How many times the coroutine reports before it stops.",
                validator: value => value < 0 ? 0 : value > 60 ? 60 : value);

            _ticks.ValueChanged += (before, after) => Log.Info("Ticks changed from " + before + " to " + after + ".");

            Log.Info("Loaded into " + GameInfo.Name + " (" + Platform.Backend + ").");

            // Anything not covered by an override is available as an event, with a priority if order matters.
            KilnEvents.FirstFrame.Subscribe(() => Log.Info("First frame."));
        }

        public override void OnReady()
        {
            // Every mod is loaded and the engine is reachable: coroutines and game types are fair game.
            Coroutines.Start(Report());
        }

        public override void OnSceneLoaded(int buildIndex, string sceneName)
        {
            if (_greet.Value)
                Log.Info("Hello, " + sceneName + " (scene " + buildIndex + ").");
        }

        public override void OnUpdate() => _frames++;

        public override void OnQuit() => Log.Info("Saw " + _frames + " frames. Goodbye.");

        private IEnumerator Report()
        {
            for (var i = 1; i <= _ticks.Value; i++)
            {
                Log.Info("Coroutine tick " + i + " of " + _ticks.Value + ".");
                yield return null;
            }
        }
    }
}
