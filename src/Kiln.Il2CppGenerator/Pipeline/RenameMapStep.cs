using System.IO;

namespace Kiln.Il2CppGenerator.Pipeline;

/// <summary>
/// Checks the rename inputs before any slow work starts: a mistyped pattern or a damaged map should
/// stop the run in the first second, not after Cpp2IL has spent minutes dumping the game.
/// </summary>
internal sealed class RenameMapStep : IGeneratorStep
{
    public string Name => "rename inputs";

    public void Run(GeneratorContext context)
    {
        var log = context.Log;
        var renames = context.Renames;

        if (renames.CompilePattern() != null)
            log.Info("Names matching the obfuscation pattern " + renames.Pattern + " will be given stable replacements.");

        if (renames.MapFile == null)
            return;

        if (renames.IgnoredMapFile != null)
        {
            log.Warn("Both " + Path.GetFileName(renames.MapFile) + " and " + Path.GetFileName(renames.IgnoredMapFile)
                + " are present in " + context.Layout.Home + ". Only " + Path.GetFileName(renames.MapFile) + " is used.");
        }

        var summary = RenameInputs.Inspect(renames.MapFile);
        log.Info("Using the rename map " + Path.GetFileName(renames.MapFile) + " (" + Describe.Count(summary.Renames, "rename", "renames") + ").");

        if (summary.UnusableLines > 0)
        {
            log.Warn(Describe.Count(summary.UnusableLines, "line", "lines") + " in the rename map will be ignored because "
                + (summary.UnusableLines == 1 ? "it is" : "they are") + " not written as ObfuscatedName;NewName.");
        }

        if (summary.Renames == 0)
            log.Warn("The rename map contains no renames, so it will have no effect.");
    }
}
