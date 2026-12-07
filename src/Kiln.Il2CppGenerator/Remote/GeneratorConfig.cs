using System;
using System.IO;
using System.Text;
using Tomlet;
using Tomlet.Attributes;

namespace Kiln.Il2CppGenerator.Remote;

/// <summary>
/// <c>Generator.cfg</c>: the generator's own settings file, in TOML. It is written once with the
/// defaults and never rewritten, so edits and comments made by hand survive.
/// </summary>
internal sealed class GeneratorConfig
{
    [TomlProperty("sources")]
    public SourcesSection Sources { get; set; } = new SourcesSection();

    internal sealed class SourcesSection
    {
        [TomlProperty("cpp2il_release")]
        [TomlPrecedingComment("Where Cpp2IL release files are downloaded from. {version} becomes the release name and {asset} the file name.")]
        public string Cpp2IlRelease { get; set; } = Endpoints.Cpp2IlRelease;

        [TomlProperty("unity_libraries")]
        [TomlPrecedingComment("Where the archive of stripped Unity base libraries is downloaded from. {version} becomes the engine version, for example 2021.3.16.")]
        public string UnityLibraries { get; set; } = Endpoints.UnityLibraries;
    }

    private static readonly string[] Preamble =
    {
        "# Settings for " + KilnInfo.Name + "'s Il2Cpp interop generator. Delete this file to get the defaults back.",
        "#",
        "# The addresses below are only contacted when something is missing from this folder, and never",
        "# when il2cpp.offline is switched on in UserData/" + KilnConfig.FileName + ". Point them at your own mirror if you keep one.",
        "#",
        "# Renaming obfuscated names: put a file called " + Pipeline.RenameInputs.MapFileName + " (or " + Pipeline.RenameInputs.CompressedMapFileName + ", gzip-compressed)",
        "# in this folder. It is plain UTF-8 text with one rename per line, written as  ObfuscatedName;NewName",
        "# Empty lines and lines starting with # are ignored. This is the format Il2CppInterop's generator reads.",
        "",
    };

    /// <summary>
    /// Reads the file, writing it with default values first when it does not exist. A file that cannot be
    /// understood is an error rather than a silent fall back to the defaults: whoever edited it wanted
    /// something other than the defaults, and quietly contacting the wrong server would be worse than stopping.
    /// </summary>
    public static GeneratorConfig LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            var fresh = new GeneratorConfig();
            fresh.Save(path);
            return fresh;
        }

        try
        {
            var document = new TomlParser().Parse(File.ReadAllText(path));
            return TomletMain.To<GeneratorConfig>(document) ?? new GeneratorConfig();
        }
        catch (Exception problem)
        {
            throw new GeneratorFailure(
                path + " is not valid: " + problem.Message,
                "Correct the file, or delete it and " + KilnInfo.Name + " will write a fresh one with the default addresses.",
                problem);
        }
    }

    public void Save(string path)
    {
        var text = new StringBuilder();
        foreach (var line in Preamble)
            text.Append(line).Append('\n');
        text.Append(TomletMain.TomlStringFrom(this));

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text.ToString());
    }

    /// <summary>Turns the file's contents into usable addresses. A key left empty means "use the default".</summary>
    public RemoteSources ToSources(string configFile)
    {
        var sources = Sources ?? new SourcesSection();
        return new RemoteSources(
            Choose(sources.Cpp2IlRelease, Endpoints.Cpp2IlRelease),
            Choose(sources.UnityLibraries, Endpoints.UnityLibraries),
            configFile);
    }

    private static string Choose(string configured, string fallback)
        => string.IsNullOrWhiteSpace(configured) ? fallback : configured.Trim();
}
