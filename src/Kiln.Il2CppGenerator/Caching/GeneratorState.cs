using System;
using System.Collections.Generic;
using System.IO;
using Tomlet;
using Tomlet.Attributes;

namespace Kiln.Il2CppGenerator.Caching;

/// <summary>
/// <c>Generator.state</c>: what the last successful run was built from and which files it produced.
/// Written by the generator only; deleting it simply forces the next launch to regenerate.
/// </summary>
internal sealed class GeneratorState
{
    /// <summary>The <see cref="InputFingerprint"/> of the last successful run. Empty when there has not been one.</summary>
    [TomlProperty("inputs")]
    public Dictionary<string, string> Inputs { get; set; } = new Dictionary<string, string>();

    /// <summary>File names, inside the interop assembly folder, that the last run put there.</summary>
    [TomlProperty("outputs")]
    public List<string> Outputs { get; set; } = new List<string>();

    /// <summary>
    /// Reads the state. A missing or damaged file yields an empty state: the worst that can follow is an
    /// unnecessary regeneration, which also repairs the file.
    /// </summary>
    public static GeneratorState Load(string path)
    {
        if (!File.Exists(path))
            return new GeneratorState();

        try
        {
            var state = TomletMain.To<GeneratorState>(new TomlParser().Parse(File.ReadAllText(path)));
            if (state == null)
                return new GeneratorState();

            state.Inputs ??= new Dictionary<string, string>();
            state.Outputs ??= new List<string>();
            return state;
        }
        catch (Exception)
        {
            return new GeneratorState();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        // Written beside the real file and renamed over it, so a crash never leaves half a state file.
        var draft = path + ".new";
        File.WriteAllText(draft, TomletMain.TomlStringFrom(this));
        File.Move(draft, path, true);
    }
}
