using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Kiln.Il2CppGenerator.Pipeline;
using Kiln.Il2CppGenerator.Tools;

namespace Kiln.Il2CppGenerator.Caching;

/// <summary>
/// Everything the generated assemblies depend on, reduced to short strings. Two runs with equal
/// fingerprints would produce the same output, so the second one can be skipped. The parts are kept
/// separately rather than hashed together so that a mismatch can be explained to the user.
/// </summary>
internal sealed class InputFingerprint
{
    /// <summary>
    /// Bumped whenever the generator itself changes in a way that alters its output, which invalidates
    /// every cache built by an older version.
    /// </summary>
    public const string PipelineRevision = "1";

    private const string Absent = "absent";

    private sealed class Part
    {
        public string Key;
        public string Label;
        public string Value;
    }

    private readonly List<Part> _parts = new List<Part>();

    private InputFingerprint()
    {
    }

    /// <summary>Reads the current inputs. The two game files are hashed in full, which takes a moment on large games.</summary>
    public static InputFingerprint Capture(GameInputs game, DumperRelease dumper, GeneratorSettings settings, RenameInputs renames, string interopVersion)
    {
        var fingerprint = new InputFingerprint();
        fingerprint.Add("pipeline", "the generator itself", PipelineRevision);
        fingerprint.Add("game_assembly", "the game's code (GameAssembly)", HashFile(game.GameAssembly));
        fingerprint.Add("metadata", "the game's metadata (global-metadata.dat)", HashFile(game.Metadata));
        fingerprint.Add("engine", "the Unity version", game.EngineVersion ?? Absent);
        fingerprint.Add("dumper", "the Cpp2IL version", dumper.Version);
        fingerprint.Add("dumper_options", "the Cpp2IL options", dumper.HasProcessors ? string.Join(",", dumper.Processors(settings)) : "fixed");
        fingerprint.Add("interop", "the Il2CppInterop version", interopVersion ?? Absent);
        fingerprint.Add("obfuscation_regex", "the obfuscation pattern (il2cpp.obfuscation_regex)", renames.Pattern);
        fingerprint.Add("rename_map", "the rename map", renames.MapFile == null ? Absent : HashFile(renames.MapFile));
        return fingerprint;
    }

    /// <summary>The form the fingerprint is stored in.</summary>
    public Dictionary<string, string> ToRecord()
    {
        var record = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in _parts)
            record[part.Key] = part.Value;
        return record;
    }

    /// <summary>
    /// Describes, in plain words, each input that differs from a stored record. Empty means the record
    /// matches. An input the record has never heard of counts as a difference.
    /// </summary>
    public List<string> DifferencesFrom(IDictionary<string, string> recorded)
    {
        var changed = new List<string>();
        foreach (var part in _parts)
        {
            if (recorded == null || !recorded.TryGetValue(part.Key, out var before) || !string.Equals(before, part.Value, StringComparison.Ordinal))
                changed.Add(part.Label);
        }

        return changed;
    }

    /// <summary>SHA-256 of a file's contents, or a fixed marker when the file does not exist.</summary>
    public static string HashFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return Absent;

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
        using var sha = SHA256.Create();
        return "sha256:" + Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    private void Add(string key, string label, string value)
        => _parts.Add(new Part { Key = key, Label = label, Value = value ?? "" });
}
