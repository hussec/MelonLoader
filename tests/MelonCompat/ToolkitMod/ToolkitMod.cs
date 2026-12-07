// A second mod, compiled against a real MelonLoader.dll like the first. Where SampleMod sticks to
// what every mod does, this one goes round the less travelled parts of the API - the helpers, the
// second settings style, manual registration, patch shielding - and writes down what it got back.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HarmonyLib;
using MelonLoader;
using MelonLoader.InternalUtils;
using MelonLoader.Logging;
using MelonLoader.NativeUtils;
using MelonLoader.Pastel;
using MelonLoader.Preferences;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(ToolkitMod.Mod), "Toolkit Mod", "2.0.0", "Mod Author")]
[assembly: MelonGame("Example Studio", "Example Game")]
[assembly: MelonGame("Example Studio", "Example Game 2")]
[assembly: MelonAdditionalCredits("Somebody Else")]
[assembly: VerifyLoaderVersion(0, 6, 0, true)]
[assembly: MelonPlatformDomain(MelonPlatformDomainAttribute.CompatibleDomains.UNIVERSAL)]
[assembly: HarmonyDontPatchAll]

namespace ToolkitMod
{
    /// <summary>Settings kept as a plain class, MelonLoader's "reflective category" style.</summary>
    public class GraphicsSettings
    {
        public int Width = 1280;
        public bool Fullscreen;
        public string Quality = "high";
    }

    public class Mod : MelonMod
    {
        public static readonly List<string> Journal = new List<string>();

        private static void Note(string key, object value) => Journal.Add(key + "=" + value);

        private readonly List<string> _frameOrder = new List<string>();
        private readonly List<string> _warnings = new List<string>();
        private MelonPreferences_ReflectiveCategory _graphics;

        public override void OnInitializeMelon()
        {
            Identity();
            Patching();
            Events();
            Settings();
            Helpers();
            Native();
            ManualRegistration();
        }

        private void Identity()
        {
            Note("melon-type", MelonTypeName);
            Note("games", Games.Length);
            Note("credits", AdditionalCredits.Credits);
            Note("semantic-version", Info.SemanticVersion.Major + "." + Info.SemanticVersion.Minor);
            Note("loader-is-0.7-or-later", MelonLoader.Properties.BuildInfo.VersionNumber >= new Semver.SemVersion(0, 7, 0));
            Note("find-melon", ReferenceEquals(FindMelon("Toolkit Mod", "Mod Author"), this));
            Note("melon-from-stack", ReferenceEquals(MelonUtils.GetMelonFromStackTrace(), this));
            Note("assembly-of-member", ReferenceEquals(MelonAssembly.GetMelonAssemblyOfMember(typeof(Mod).GetMethod(nameof(OnInitializeMelon))), MelonAssembly));
            Note("melons-in-assembly", MelonAssembly.LoadedMelons.Count);
            Note("incompatibilities", FindIncompatiblitiesFromContext().Length);
            Note("game", UnityInformationHandler.GameDeveloper + "/" + UnityInformationHandler.GameName + " " + UnityInformationHandler.GameVersion);
            Note("current-game-matches", Games[0].IsCompatible(MelonUtils.CurrentGameAttribute));
            Note("registered", Registered);
        }

        private void Patching()
        {
            // [HarmonyDontPatchAll] is on the assembly, so the patch class below must not have been applied.
            Note("auto-patch-skipped", Numbers.One());

            HarmonyInstance.Patch(AccessTools.Method(typeof(Numbers), nameof(Numbers.Two)), postfix: new HarmonyMethod(typeof(Mod), nameof(AddTen)));
            Note("manual-patch", Numbers.Two());

            // Guarded carries [PatchShield]: the loader is expected to refuse the patch quietly.
            HarmonyInstance.Patch(AccessTools.Method(typeof(Guarded), nameof(Guarded.Three)), postfix: new HarmonyMethod(typeof(Mod), nameof(AddTen)));
            Note("shielded-patch", Guarded.Three());
        }

        private void Events()
        {
            MelonEvents.OnUpdate.Subscribe(() => _frameOrder.Add("late"), 100);
            MelonEvents.OnUpdate.Subscribe(() => _frameOrder.Add("early"), -100);
            MelonEvents.OnUpdate.Subscribe(() => _frameOrder.Add("once"), 0, true);
            OnUnregister.Subscribe(() => Journal.Add("on-unregister-event"));

            MelonLogger.WarningCallbackHandler += (section, text) => _warnings.Add(section + "|" + text);
            LoggerInstance.Warning("watch out");
            Note("warning-callback", _warnings.LastOrDefault());
        }

        private void Settings()
        {
            // A category in a file of its own.
            string file = Path.Combine(MelonEnvironment.UserDataDirectory, "Toolkit.cfg");
            var category = MelonPreferences.CreateCategory("Toolkit");
            category.SetFilePath(file);
            var speed = category.CreateEntry("Speed", 1.5);
            var level = category.CreateEntry("Level", 5, dont_save_default: true);
            category.CreateEntry("Temporary", "kept under a new name");
            category.CreateEntry("Scrap", 0);
            category.CreateEntry("NeverSaved", 0);
            Note("delete-unsaved", category.DeleteEntry("NeverSaved"));
            category.SaveToFile(false);
            Note("rename", category.RenameEntry("Temporary", "Label"));
            Note("delete", category.DeleteEntry("Scrap"));
            category.SaveToFile(false);
            Note("own-file", string.Join(" / ", File.ReadAllLines(file).Where(line => line.Length != 0).ToArray()));

            level.Value = 6;
            speed.Value = 2.25;
            category.SaveToFile(false);
            Note("own-file-after-edit", string.Join(" / ", File.ReadAllLines(file).Where(line => line.Length != 0).ToArray()));
            Note("lookup", MelonPreferences.GetEntryValue<double>("Toolkit", "Speed") + "," + MelonPreferences.HasEntry("Toolkit", "Scrap") + "," + (MelonPreferences.GetCategory("Toolkit") == category));

            // A reflective category, in the shared file.
            _graphics = MelonPreferences.CreateCategory<GraphicsSettings>("Graphics", "Graphics");
            var graphics = _graphics.GetValue<GraphicsSettings>();
            Note("reflective-defaults", graphics.Width + "," + graphics.Fullscreen + "," + graphics.Quality);
            graphics.Width = 1920;
            _graphics.SaveToFile(false);
        }

        private void Helpers()
        {
            Note("clamp", MelonUtils.Clamp(15, 0, 10));
            Note("plural", "melon".MakePlural(2) + "," + "melon".MakePlural(1));
            Note("bytes", new byte[] { 1, 2, 255 }.ToString("X2"));
            Note("type-name", MelonUtils.IsTypeEqualToName(typeof(Mod), "MelonMod") + "," + MelonUtils.IsTypeEqualToFullName(typeof(Mod), "MelonLoader.MelonBase"));
            Note("has-flag", EnumExtensions.HasFlag(FileAccess.ReadWrite, FileAccess.Read));
            Note("valid-types", MelonAssembly.Assembly.GetValidTypes(type => type.Namespace == "ToolkitMod" && type.IsPublic).Count());
            Note("managed-dll", MelonUtils.IsManagedDLL(MelonAssembly.Location));
            Note("pull-attribute", MelonUtils.PullAttributeFromAssembly<MelonInfoAttribute>(MelonAssembly.Assembly).Name);
            Note("tuple", new LemonTuple<int, string>(7, "seven").Item2);
            Note("pastel", "hi".Pastel(ColorARGB.FromArgb(255, 1, 2, 3)).Replace("\u001b", "ESC"));
            Note("pastel-hex", "hi".Pastel("#0A0B0C").Replace("\u001b", "ESC"));
            Note("platform-known", MelonUtils.CurrentPlatform != 0);
            Note("domain", MelonUtils.CurrentDomain == (MelonUtils.IsGameIl2Cpp() ? MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP : MelonPlatformDomainAttribute.CompatibleDomains.MONO));
            Note("folders", Path.GetFileName(MelonEnvironment.ModsDirectory) + "," + Path.GetFileName(MelonEnvironment.PluginsDirectory) + "," + Path.GetFileName(MelonEnvironment.UserLibsDirectory));
            Note("command-line", MelonLaunchOptions.CommandLineArgs.Length > 0);

            string scratch = Path.Combine(MelonEnvironment.UserDataDirectory, "scratch.txt");
            File.WriteAllText(scratch, "abc");
            Note("sha256", MelonUtils.ComputeSimpleSHA256Hash(scratch));
            Note("sha256-missing-file", MelonUtils.ComputeSimpleSHA256Hash(scratch + ".nope") == null);
            Note("loader-hash", MelonUtils.HashCode.Length);

            var ini = new IniFile(Path.Combine(MelonEnvironment.UserDataDirectory, "legacy.ini"));
            ini.SetInt("Video", "Width", 800);
            ini.SetString("Video", "Mode", " windowed ");
            ini.SetBool("Audio", "Muted", true);
            ini.SetInt("Video", "Width", 1024);
            Note("ini", ini.GetInt("video", "WIDTH") + "," + ini.GetString("Video", "Mode") + "," + ini.GetBool("Audio", "Muted") + "," + ini.HasKey("Audio", "Volume") + "," + ini.GetFloat("Audio", "Volume", 0.5f));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int GetProcessId();

        private void Native()
        {
            var bytes = new byte[] { 0x10, 0x20, 0x30, 0x40, 0x20, 0x31, 0x40 };
            var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                IntPtr start = pinned.AddrOfPinnedObject();
                Note("sigscan", CppUtils.Sigscan(start, bytes.Length, "20 ?? 40").ToInt64() - start.ToInt64());
                Note("sigscan-all", CppUtils.SigscanAll(start, bytes.Length, "20 ?? 40").Length);
                Note("sigscan-miss", CppUtils.Sigscan(start, bytes.Length, "99 98") == IntPtr.Zero);
            }
            finally
            {
                pinned.Free();
            }

            if (MelonUtils.IsUnix)
            {
                var libc = MelonLoader.NativeLibrary.Load("libc.so.6");
                Note("native-call", libc.GetExport<GetProcessId>("getpid")() == Process.GetCurrentProcess().Id);
            }
            else
            {
                Note("native-call", "not attempted on this system");
            }
        }

        private void ManualRegistration()
        {
            var helper = CreateWrapper<Helper>("Toolkit Helper", "Mod Author", "1.0.0");
            Note("helper-registered", helper.Register() + "," + helper.Registered);
            Note("helper-findable", ReferenceEquals(FindMelon("Toolkit Helper", "Mod Author"), helper));
        }

        public override void OnUpdate()
        {
            if (_frameOrder.Count != 0)
            {
                Note("frame-order", string.Join(",", _frameOrder.ToArray()));
                _frameOrder.Clear();
            }
        }

        public override void OnDeinitializeMelon() => Note("deinit", "registered:" + Registered);

        private static void AddTen(ref int __result) => __result += 10;
    }

    /// <summary>A melon that is not declared with [MelonInfo] but created and registered by code.</summary>
    public class Helper : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Mod.Journal.Add("helper-init=" + Info.Name + " " + Info.Version);
            LoggerInstance.Msg("The helper is running.");
        }
    }

    public static class Numbers
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int One() => 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Two() => 2;
    }

    [PatchShield]
    public static class Guarded
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Three() => 3;
    }

    [HarmonyPatch(typeof(Numbers), nameof(Numbers.One))]
    internal static class NeverApplied
    {
        private static void Postfix(ref int __result) => __result = 100;
    }
}
