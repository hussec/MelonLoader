namespace Kiln.Il2CppGenerator;

/// <summary>
/// The loader settings the generator acts on, copied out of the <c>[il2cpp]</c> section once so the
/// rest of the code never reaches back into global state.
/// </summary>
internal sealed class GeneratorSettings
{
    /// <summary>Rebuild even when nothing has changed.</summary>
    public bool ForceRegenerate { get; init; }

    /// <summary>Never open a network connection; work from what is already on disk.</summary>
    public bool Offline { get; init; }

    /// <summary>Pattern that recognises obfuscated names, or empty.</summary>
    public string ObfuscationRegex { get; init; } = "";

    /// <summary>Cpp2IL release to use instead of the built-in default, or empty.</summary>
    public string DumperVersion { get; init; } = "";

    public bool CallAnalyser { get; init; }

    public bool NativeMethodDetector { get; init; }

    /// <summary>Leave Cpp2IL's dummy assemblies on disk afterwards, for anyone who wants to inspect them.</summary>
    public bool KeepDumperOutput { get; init; }

    /// <summary>Ask the tools for their detailed output as well.</summary>
    public bool Verbose { get; init; }

    public static GeneratorSettings FromLoader()
    {
        var active = KilnConfig.Active;
        var il2cpp = active.Il2Cpp;
        return new GeneratorSettings
        {
            ForceRegenerate = il2cpp.ForceRegenerate,
            Offline = il2cpp.Offline,
            ObfuscationRegex = il2cpp.ObfuscationRegex ?? "",
            DumperVersion = il2cpp.DumperVersion ?? "",
            CallAnalyser = il2cpp.CallAnalyzer,
            NativeMethodDetector = il2cpp.NativeMethodDetector,
            KeepDumperOutput = il2cpp.KeepDumperOutput,
            Verbose = active.Loader.Debug,
        };
    }
}
