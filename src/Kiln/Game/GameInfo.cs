using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityVersion = AssetRipper.Primitives.UnityVersion;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Kiln.Logging;

namespace Kiln.Game;

/// <summary>What Kiln could learn about the game from its data files.</summary>
public static class GameInfo
{
    public const string Unknown = "UNKNOWN";

    /// <summary>Product name from the player settings.</summary>
    public static string Name { get; private set; } = Unknown;

    /// <summary>Company name from the player settings.</summary>
    public static string Developer { get; private set; } = Unknown;

    /// <summary>The game's own version string.</summary>
    public static string Version { get; private set; } = Unknown;

    /// <summary>The Unity release the game was built with. <see cref="UnityVersion.MinVersion"/> when undetectable.</summary>
    public static UnityVersion EngineVersion { get; private set; } = UnityVersion.MinVersion;

    private static readonly Regex EngineVersionShape = new Regex(@"^[0-9]+\.[0-9]+\.[0-9]+[abcfpx][0-9]+");

    internal static void Detect()
    {
        var overridden = KilnConfig.Active.Unity.VersionOverride;
        if (!string.IsNullOrEmpty(overridden))
            EngineVersion = ParseEngineVersion(overridden);

        Attempt("player settings", ReadPlayerSettings);

        if (Name == Unknown || Developer == Unknown)
            Attempt("app.info", ReadAppInfo);

        if (EngineVersion == UnityVersion.MinVersion)
            Attempt("engine version", ReadEngineVersionFromHeaders);
    }

    private static void Attempt(string what, Action read)
    {
        try
        {
            read();
        }
        catch (Exception failure)
        {
            // Every source here is best-effort: games strip, pack and encrypt these files in many ways.
            Log.Core.Debug("Could not read " + what + ": " + failure);
        }
    }

    // ---- the proper way: parse the serialised PlayerSettings ---------------------------------

    private static void ReadPlayerSettings()
    {
        var data = Paths.GameDataDirectory;
        var manager = new AssetsManager();
        try
        {
            var file = OpenGlobalManagers(manager, data);
            if (file == null)
                return;

            using (var classData = typeof(GameInfo).Assembly.GetManifestResourceStream("Kiln.classdata.tpk"))
            {
                if (classData != null)
                    manager.LoadClassPackage(classData);
            }

            var metadata = file.file.Metadata;
            if (!metadata.TypeTreeEnabled)
                manager.LoadClassDatabaseFromPackage(metadata.UnityVersion);

            if (EngineVersion == UnityVersion.MinVersion)
                EngineVersion = ParseEngineVersion(metadata.UnityVersion);

            var settings = file.file.GetAssetsOfType(AssetClassID.PlayerSettings);
            if (settings.Count == 0)
                return;

            var root = manager.GetBaseField(file, settings[0]);
            if (root == null)
                return;

            Name = Text(root, "productName") ?? Name;
            Developer = Text(root, "companyName") ?? Developer;
            Version = Text(root, "bundleVersion") ?? Version;
        }
        finally
        {
            manager.UnloadAll();
        }
    }

    private static AssetsFileInstance OpenGlobalManagers(AssetsManager manager, string data)
    {
        foreach (var name in new[] { "globalgamemanagers", "mainData" })
        {
            var loose = Path.Combine(data, name);
            if (File.Exists(loose))
                return manager.LoadAssetsFile(loose, true);
        }

        // Compressed builds pack the same file inside data.unity3d.
        var bundle = Path.Combine(data, "data.unity3d");
        if (!File.Exists(bundle))
            return null;

        return manager.LoadAssetsFileFromBundle(manager.LoadBundleFile(bundle), "globalgamemanagers");
    }

    private static string Text(AssetTypeValueField root, string field)
    {
        var value = root.Get(field);
        if (value == null || value.IsDummy)
            return null;

        var text = value.AsString;
        return string.IsNullOrEmpty(text) ? null : text;
    }

    // ---- fallbacks ---------------------------------------------------------------------------

    /// <summary>Unity writes the company on the first line of app.info and the product on the second.</summary>
    private static void ReadAppInfo()
    {
        var path = Path.Combine(Paths.GameDataDirectory, "app.info");
        if (!File.Exists(path))
            return;

        var lines = File.ReadAllLines(path);
        if (lines.Length < 2)
            return;

        if (Developer == Unknown && lines[0].Trim().Length > 0)
            Developer = lines[0].Trim();
        if (Name == Unknown && lines[1].Trim().Length > 0)
            Name = lines[1].Trim();
    }

    private static void ReadEngineVersionFromHeaders()
    {
#if WINDOWS
        // The player binary carries the engine version in its version resource.
        var binary = Paths.UnityPlayerLibrary ?? Paths.GameExecutable;
        if (File.Exists(binary))
        {
            var parsed = ParseEngineVersion(FileVersionInfo.GetVersionInfo(binary).FileVersion);
            if (parsed != UnityVersion.MinVersion)
            {
                EngineVersion = parsed;
                return;
            }
        }
#endif
        var data = Paths.GameDataDirectory;

        // Serialised files store the version as a zero-terminated string near the start; the offset
        // moved when the header grew, so try both.
        var managers = Path.Combine(data, "globalgamemanagers");
        if (File.Exists(managers))
        {
            using (var stream = File.OpenRead(managers))
            {
                foreach (var offset in new[] { 0x14, 0x30 })
                {
                    var text = ReadCString(stream, offset);
                    if (EngineVersionShape.IsMatch(text))
                    {
                        EngineVersion = ParseEngineVersion(text);
                        return;
                    }
                }
            }
        }

        var bundle = Path.Combine(data, "data.unity3d");
        if (File.Exists(bundle))
        {
            using (var stream = File.OpenRead(bundle))
                EngineVersion = ParseEngineVersion(ReadCString(stream, 0x12));
        }
    }

    private static string ReadCString(Stream stream, int offset)
    {
        stream.Seek(offset, SeekOrigin.Begin);
        var text = new StringBuilder();
        for (var i = 0; i < 64; i++)
        {
            var next = stream.ReadByte();
            if (next <= 0)
                break;
            text.Append((char)next);
        }
        return text.ToString().Trim();
    }

    private static UnityVersion ParseEngineVersion(string text)
    {
        if (string.IsNullOrEmpty(text))
            return UnityVersion.MinVersion;

        try
        {
            return UnityVersion.Parse(text.Trim());
        }
        catch (Exception)
        {
            return UnityVersion.MinVersion;
        }
    }
}
