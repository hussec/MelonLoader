// A mod that uses the API MelonLoader had before 0.3, which Kiln's compatibility layer leaves out
// on purpose (see docs/melonloader-compat.md).
//
// It is the control for the binary-compatibility check: the check must report every reference this
// file makes into the omitted API, and fail. A check that passed this mod would prove nothing about
// the others.
//
// MelonLoader 0.7 refuses to compile new code against these members (they are obsolete "as error"),
// which is why the class is itself marked obsolete: only binaries built years ago still carry such
// references.

using System;
using MelonLoader;

[assembly: MelonInfo(typeof(LegacyMod.Mod), "Legacy Mod", "0.1.0", "Mod Author")]
[assembly: MelonGame("Example Studio", "Example Game")]

namespace LegacyMod
{
    [Obsolete]
    public class Mod : MelonMod
    {
        [Obsolete]
        public override void OnApplicationStart()
        {
            MelonModLogger.Log("Hello from 2020.");
            MelonPrefs.RegisterCategory("Legacy", "Legacy Mod");
            MelonPrefs.RegisterInt("Legacy", "Count", 1);
        }
    }
}
