namespace Kiln.Tests;

internal static class ConfigTests
{
    internal static void Run()
    {
        Check.Section("KilnConfig hand-off");

        var original = new KilnConfig { BaseDirectory = "/games/Some Game" };
        original.Loader.Debug = true;
        original.Loader.HarmonyVerbosity = KilnConfig.HarmonyVerbosity.IL;
        original.Loader.ScanSubfolders = false;
        original.Logging.MaxFiles = 3;
        original.MonoDebugger.Address = "0.0.0.0";
        original.Unity.VersionOverride = "2021.3.16f1";
        original.Il2Cpp.ObfuscationRegex = "^[A-Z]{11}$";

        var copy = KilnConfig.FromHandoff(original.ToHandoff());
        Check.Equal("/games/Some Game", copy.BaseDirectory, "base directory survives (it is not part of the TOML)");
        Check.That(copy.Loader.Debug, "booleans survive");
        Check.Equal(KilnConfig.HarmonyVerbosity.IL, copy.Loader.HarmonyVerbosity, "enums survive");
        Check.That(!copy.Loader.ScanSubfolders, "a default-true value can be switched off");
        Check.Equal(3, copy.Logging.MaxFiles, "integers survive");
        Check.Equal("0.0.0.0", copy.MonoDebugger.Address, "strings survive");
        Check.Equal("^[A-Z]{11}$", copy.Il2Cpp.ObfuscationRegex, "regex text survives unescaped");
        Check.Equal("2021.3.16f1", copy.Unity.VersionOverride, "nested sections survive");

        var defaults = KilnConfig.FromHandoff("/only/a/path");
        Check.Equal("/only/a/path", defaults.BaseDirectory, "a hand-off with no TOML still yields the directory");
        Check.That(defaults.Loader.ScanSubfolders && defaults.Logging.MaxFiles == 10 && defaults.MonoDebugger.Port == 55555, "and everything else is default");

        Check.That(KilnConfig.FromHandoff(null) != null, "a missing hand-off yields defaults rather than null");
    }
}
