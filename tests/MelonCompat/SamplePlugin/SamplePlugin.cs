// A plugin as a MelonLoader author would write it: compiled against a real MelonLoader.dll, loaded
// before the game starts, and declared for every game.

using System.Collections.Generic;
using MelonLoader;

[assembly: MelonInfo(typeof(SamplePlugin.Plugin), "Sample Plugin", "0.9.0", "Plugin Author")]
[assembly: MelonGame]
[assembly: MelonID("example.sample-plugin")]

namespace SamplePlugin
{
    public class Plugin : MelonPlugin
    {
        public static readonly List<string> Journal = new List<string>();

        public override void OnPreInitialization()
        {
            Journal.Add("pre-initialization");
            LoggerInstance.Msg("Before the game is initialised.");
        }

        public override void OnApplicationEarlyStart() => Journal.Add("early-start");
        public override void OnPreModsLoaded() => Journal.Add("pre-mods-loaded");
        public override void OnPreSupportModule() => Journal.Add("pre-support-module");
        public override void OnApplicationStarted() => Journal.Add("application-started");
        public override void OnInitializeMelon() => Journal.Add("init");
        public override void OnLateInitializeMelon() => Journal.Add("late-init");

        public override void OnApplicationQuit()
        {
            Journal.Add("quit");
            MelonLogger.Msg("The plugin says goodbye through the static logger.");
        }
    }
}
