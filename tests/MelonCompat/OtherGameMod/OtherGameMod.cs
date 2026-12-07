// A mod declared for a different game than the one the test harness pretends to run. It must be
// turned away, and its code must never run.

using MelonLoader;

[assembly: MelonInfo(typeof(OtherGameMod.Mod), "Other Game Mod", "1.0.0", "Mod Author")]
[assembly: MelonGame("Another Studio", "Another Game")]

namespace OtherGameMod
{
    public class Mod : MelonMod
    {
        public static bool Ran;

        public override void OnEarlyInitializeMelon() => Ran = true;
        public override void OnInitializeMelon() => Ran = true;
    }
}
