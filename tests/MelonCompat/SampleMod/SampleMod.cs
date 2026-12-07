// A mod as a MelonLoader author would write it. It knows nothing of Kiln: it is compiled against a
// real MelonLoader.dll and uses the parts of the API that nearly every mod uses.

using System;
using System.Collections;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Preferences;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(SampleMod.Mod), "Sample Mod", "1.2.3", "Mod Author", "https://example.invalid/sample-mod")]
[assembly: MelonGame("Example Studio", "Example Game")]
[assembly: MelonColor(255, 255, 140, 0)]
[assembly: MelonAuthorColor(255, 100, 149, 237)]
[assembly: MelonPriority(5)]
[assembly: MelonOptionalDependencies("LibraryThatIsNotInstalled")]

namespace SampleMod
{
    public enum Difficulty { Easy, Normal, Hard }

    public class Mod : MelonMod
    {
        // What happened, in order. The test harness reads this; a real mod would not need it.
        public static readonly System.Collections.Generic.List<string> Journal = new System.Collections.Generic.List<string>();

        private MelonPreferences_Category _settings;
        private MelonPreferences_Entry<int> _spawnCount;
        private MelonPreferences_Entry<string> _greeting;
        private MelonPreferences_Entry<float> _volume;
        private MelonPreferences_Entry<bool> _enabled;
        private MelonPreferences_Entry<Difficulty> _difficulty;
        private MelonPreferences_Entry<string[]> _favourites;
        private MelonPreferences_Entry<int> _spacedKey;

        private int _frames;
        private int _framesViaEvent;
        private object _coroutine;

        public override void OnEarlyInitializeMelon()
        {
            Journal.Add("early");
            LoggerInstance.Msg("Early initialisation.");
        }

        public override void OnInitializeMelon()
        {
            Journal.Add("init");
            LoggerInstance.Msg($"{Info.Name} v{Info.Version} by {Info.Author} is starting on MelonLoader {MelonLoader.Properties.BuildInfo.Version}.");
            MelonLogger.Msg("A line through the static logger.");
            LoggerInstance.Msg(System.ConsoleColor.Cyan, "A line in a console colour.");
            LoggerInstance.Warning("A warning.");

            _settings = MelonPreferences.CreateCategory("SampleMod", "Sample Mod");
            _spawnCount = _settings.CreateEntry("SpawnCount", 3, "Spawn count", "How many things to spawn.");
            _greeting = _settings.CreateEntry("Greeting", "hello");
            _volume = _settings.CreateEntry("Volume", 0.5f, description: "Between 0 and 1.", validator: new ValueRange<float>(0f, 1f));
            _enabled = _settings.CreateEntry("Enabled", true);
            _difficulty = _settings.CreateEntry("Difficulty", Difficulty.Normal);
            _favourites = _settings.CreateEntry("Favourites", new[] { "apple", "melon" });
            _spacedKey = _settings.CreateEntry("Key With Spaces", 7);
            _spawnCount.OnEntryValueChanged.Subscribe((before, after) => Journal.Add($"spawn-count:{before}->{after}"));

            LoggerInstance.Msg($"Settings: SpawnCount={_spawnCount.Value}, Greeting={_greeting.Value}, Volume={_volume.Value}, Difficulty={_difficulty.Value}.");

            // Out of range on purpose: the validator is expected to pull it back to 1.
            _volume.Value = 5f;
            Journal.Add("volume:" + _volume.Value);

            MelonEvents.OnUpdate.Subscribe(() => _framesViaEvent++);
            _coroutine = MelonCoroutines.Start(CountToThree());

            // The patch class below is applied automatically; this one is applied by hand.
            HarmonyInstance.Patch(
                AccessTools.Method(typeof(Calculator), nameof(Calculator.Twice)),
                prefix: new HarmonyMethod(typeof(Mod), nameof(TwiceBecomesThrice)));

            Journal.Add("answer:" + Calculator.Answer());
            Journal.Add("twice:" + Calculator.Twice(4));

            string userData = MelonEnvironment.UserDataDirectory;
            Journal.Add("userdata-exists:" + Directory.Exists(userData));
            LoggerInstance.Msg("User data lives in " + userData + ". Il2Cpp game: " + MelonUtils.IsGameIl2Cpp() + ". " + "setting".MakePlural(_settings.Entries.Count) + ": " + _settings.Entries.Count + ".");
        }

        public override void OnLateInitializeMelon() => Journal.Add("late-init");

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Journal.Add($"scene-loaded:{buildIndex}:{sceneName}");
            LoggerInstance.Msg($"Scene {sceneName} ({buildIndex}) was loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName) => Journal.Add($"scene-initialized:{buildIndex}:{sceneName}");
        public override void OnSceneWasUnloaded(int buildIndex, string sceneName) => Journal.Add($"scene-unloaded:{buildIndex}:{sceneName}");

        public override void OnUpdate() => _frames++;
        public override void OnPreferencesSaved() => Journal.Add("preferences-saved");
        public override void OnPreferencesSaved(string filepath) => Journal.Add("preferences-saved:" + Path.GetFileName(filepath));

        public override void OnApplicationQuit()
        {
            Journal.Add($"quit:frames={_frames},event-frames={_framesViaEvent}");
            LoggerInstance.Msg("Goodbye.");
        }

        public override void OnDeinitializeMelon() => Journal.Add("deinit");

        private IEnumerator CountToThree()
        {
            for (int i = 1; i <= 3; i++)
            {
                Journal.Add("coroutine:" + i);
                yield return null;
            }
        }

        private static bool TwiceBecomesThrice(int value, ref int __result)
        {
            __result = value * 3;
            return false;
        }
    }

    // Stands in for game code. Not inlined, as with anything a mod patches: a call the JIT has already
    // folded into its caller no longer goes through the method, patched or not.
    public static class Calculator
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Answer() => 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Twice(int value) => value * 2;
    }

    [HarmonyPatch(typeof(Calculator), nameof(Calculator.Answer))]
    internal static class AnswerPatch
    {
        private static void Postfix(ref int __result) => __result = 42;
    }
}
