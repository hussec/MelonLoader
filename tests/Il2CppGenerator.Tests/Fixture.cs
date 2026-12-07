using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Il2CppGenerator.Tools;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>A pretend game install in a temporary folder, and the generator context that goes with it.</summary>
internal sealed class Fixture
{
    public const string Engine = "2021.3.16";
    public const string InteropVersion = "1.2.3-test";

    public string Root { get; }
    public GeneratorLayout Layout { get; }
    public GameInputs Game { get; }
    public RecordingFetcher Fetcher { get; } = new RecordingFetcher();

    /// <summary>Every line the generator logged since the fixture was created.</summary>
    public List<string> LogLines => Program.LogLines;

    public Fixture(string name)
    {
        Root = Path.Combine(Program.Sandbox, name + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        var game = Path.Combine(Root, "My Game");
        var metadata = Path.Combine(game, "Game_Data", "il2cpp_data", "Metadata");
        Directory.CreateDirectory(metadata);
        File.WriteAllText(Path.Combine(game, "GameAssembly.so"), "native code, version 1");
        File.WriteAllText(Path.Combine(metadata, "global-metadata.dat"), "metadata, version 1");

        Layout = new GeneratorLayout(
            Path.Combine(Root, "Kiln", "Dependencies", GeneratorLayout.FolderName),
            Path.Combine(Root, "Kiln", "Il2CppAssemblies"));
        Directory.CreateDirectory(Layout.Home);

        Game = new GameInputs
        {
            GameDirectory = game,
            ExecutableName = "Game",
            GameAssembly = Path.Combine(game, "GameAssembly.so"),
            Metadata = Path.Combine(metadata, "global-metadata.dat"),
            EngineVersion = Engine,
        };

        Program.LogLines.Clear();
    }

    public GeneratorContext Context(GeneratorSettings settings = null, HostOs os = HostOs.Linux, string architecture = "x64", GameInputs game = null)
    {
        settings ??= new GeneratorSettings();
        return new GeneratorContext
        {
            Log = new Logger("Il2CppGenerator"),
            Settings = settings,
            Layout = Layout,
            Game = game ?? Game,
            Sources = new GeneratorConfig().ToSources(Layout.ConfigFile),
            Supply = new FileSupply(settings.Offline, () => Fetcher, new Logger("Il2CppGenerator"), Layout.ConfigFile),
            Dumper = DumperRelease.Resolve(settings.DumperVersion, os, architecture),
            Renames = RenameInputs.Locate(Layout.Home, settings.ObfuscationRegex),
            InteropVersion = InteropVersion,
        };
    }

    public static void WriteZip(string path, params (string Name, string Content)[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(content);
        }
    }
}

/// <summary>Stands in for the network: notes what was asked for and writes canned content.</summary>
internal sealed class RecordingFetcher : IFileFetcher
{
    public List<string> Requests { get; } = new List<string>();

    /// <summary>When set, every fetch fails with this explanation.</summary>
    public string FailWith { get; set; }

    /// <summary>Writes the file a request should produce. The default writes a line of text.</summary>
    public Action<string, string> Respond { get; set; } = (address, destination) => File.WriteAllText(destination, "downloaded from " + address);

    public void Fetch(string address, string destination)
    {
        Requests.Add(address);
        if (FailWith != null)
            throw new FetchException(FailWith);

        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        Respond(address, destination);
    }
}
