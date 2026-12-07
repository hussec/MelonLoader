using System.IO;
using Kiln.Il2CppGenerator.Remote;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>Generator.cfg: created with defaults, read back unchanged, and overridable key by key.</summary>
internal static class ConfigTests
{
    internal static void Run()
    {
        Check.Section("Generator.cfg");

        var fixture = new Fixture("config");
        var path = fixture.Layout.ConfigFile;

        var created = GeneratorConfig.LoadOrCreate(path);
        Check.That(File.Exists(path), "a missing file is written out");
        Check.Equal(Endpoints.Cpp2IlRelease, created.Sources.Cpp2IlRelease, "a fresh file has the default Cpp2IL address");
        Check.Equal(Endpoints.UnityLibraries, created.Sources.UnityLibraries, "a fresh file has the default Unity library address");

        var text = File.ReadAllText(path);
        Check.Contains(text, "[sources]", "the file has a [sources] table");
        Check.Contains(text, "cpp2il_release = \"" + Endpoints.Cpp2IlRelease + "\"", "the Cpp2IL address is written as a plain key");
        Check.Contains(text, "unity_libraries = \"" + Endpoints.UnityLibraries + "\"", "the Unity library address is written as a plain key");
        Check.Contains(text, "RenameMap.csv", "the file explains where a rename map goes");
        Check.Contains(text, "ObfuscatedName;NewName", "the file explains the rename map format");

        var reread = GeneratorConfig.LoadOrCreate(path);
        Check.Equal(created.Sources.Cpp2IlRelease, reread.Sources.Cpp2IlRelease, "reading the file back gives the same Cpp2IL address");
        Check.Equal(created.Sources.UnityLibraries, reread.Sources.UnityLibraries, "reading the file back gives the same Unity library address");
        Check.Equal(text, File.ReadAllText(path), "reading does not rewrite the file");

        var custom = new GeneratorConfig();
        custom.Sources.Cpp2IlRelease = "https://mirror.example/tools/{version}/{asset}";
        custom.Sources.UnityLibraries = "https://mirror.example/unity/{version}.zip";
        custom.Save(path);
        var roundTripped = GeneratorConfig.LoadOrCreate(path);
        Check.Equal("https://mirror.example/tools/{version}/{asset}", roundTripped.Sources.Cpp2IlRelease, "a changed Cpp2IL address survives a save and load");
        Check.Equal("https://mirror.example/unity/{version}.zip", roundTripped.Sources.UnityLibraries, "a changed Unity library address survives a save and load");

        File.WriteAllText(path, "[sources]\nunity_libraries = \"https://mirror.example/u/{version}.zip\"\n");
        var partial = GeneratorConfig.LoadOrCreate(path).ToSources(path);
        Check.Equal("https://mirror.example/u/2021.3.16.zip", partial.UnityLibraries("2021.3.16"), "one key can be overridden on its own");
        Check.Equal("https://github.com/SamboyCoding/Cpp2IL/releases/download/1.0.0/x", partial.DumperAsset("1.0.0", "x"), "...leaving the other at its default");

        File.WriteAllText(path, "[sources]\ncpp2il_release = \"\"\nunity_libraries = \"   \"\n");
        var blank = GeneratorConfig.LoadOrCreate(path).ToSources(path);
        Check.Equal("https://unity.bepinex.dev/libraries/2021.3.16.zip", blank.UnityLibraries("2021.3.16"), "an empty value means the default");

        File.WriteAllText(path, "# nothing but a comment\n");
        Check.Equal("https://unity.bepinex.dev/libraries/2021.3.16.zip", GeneratorConfig.LoadOrCreate(path).ToSources(path).UnityLibraries("2021.3.16"), "a file with no keys means all defaults");

        File.WriteAllText(path, "[sources\nunity_libraries = oops");
        var invalid = Check.Fails(() => GeneratorConfig.LoadOrCreate(path), "a file that is not valid TOML stops the run");
        Check.Contains(invalid.Message, path, "...the message names the file");
        Check.Contains(invalid.Advice, "delete it", "...and the advice says how to recover");
        Check.Equal("[sources\nunity_libraries = oops", File.ReadAllText(path), "...without overwriting what the user wrote");
    }
}
