using System.Diagnostics.CodeAnalysis;
using Tomlet;

namespace Kiln.Bootstrap.Config;

/// <summary>
/// Produces the configuration in force for this process: the defaults, overlaid with
/// UserData/Kiln.cfg, overlaid with the launch options.
/// </summary>
internal static class ConfigStore
{
    private const string UserDataFolder = "UserData";

    // Tomlet is not annotated for trimming. The types it touches are rooted in TrimmerRoots.xml.
    private const string TomletJustification = "KilnConfig and its nested types are preserved by TrimmerRoots.xml.";

    /// <summary>
    /// Anything worth telling the user that happened while loading. The log cannot be opened
    /// until the configuration is known, so these are written once it has been.
    /// </summary>
    public static List<string> Complaints { get; } = [];

    /// <summary>The effective configuration in the form the managed core reads it back.</summary>
    public static string Handoff { get; private set; } = "";

    public static KilnConfig Load(LaunchArguments arguments)
    {
        string baseDirectory = ResolveBaseDirectory(arguments);
        KilnConfig config = ReadFile(Path.Combine(baseDirectory, UserDataFolder, KilnConfig.FileName));

        LaunchOptions.Apply(config, arguments, Complaints);
        config.BaseDirectory = baseDirectory;

        KilnConfig.Active = config;
        Handoff = Serialise(config, forHandoff: true);
        return config;
    }

    private static string ResolveBaseDirectory(LaunchArguments arguments)
    {
        if (!arguments.Has(LaunchOptions.BaseDirectory))
            return GameInfo.InstallDirectory;

        if (arguments.TryGetValue(LaunchOptions.BaseDirectory, out string requested) && Directory.Exists(requested))
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(requested));

        Complaints.Add($"Launch option --{LaunchOptions.BaseDirectory} does not name an existing folder; using '{GameInfo.InstallDirectory}'.");
        return GameInfo.InstallDirectory;
    }

    private static KilnConfig ReadFile(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = new KilnConfig();
            TryWriteFile(path, defaults, existing: null);
            return defaults;
        }

        KilnConfig config;
        string existing;
        try
        {
            existing = File.ReadAllText(path);
            config = Parse(existing);
        }
        catch (Exception problem)
        {
            // The file stays as the user left it so that a typo can be corrected rather than lost.
            Complaints.Add($"'{path}' could not be read and the default settings are in use: {problem.Message}");
            return new KilnConfig();
        }

        Normalise(config);

        // Writing the parsed result back adds settings introduced since the file was created.
        TryWriteFile(path, config, existing);
        return config;
    }

    private static void TryWriteFile(string path, KilnConfig config, string? existing)
    {
        try
        {
            string text = Serialise(config, forHandoff: false);
            if (text == existing)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        catch (Exception problem)
        {
            Complaints.Add($"'{path}' could not be written: {problem.Message}");
        }
    }

    /// <summary>Replaces values that parse but make no sense, so the rest of the loader need not check.</summary>
    private static void Normalise(KilnConfig config)
    {
        var defaults = new KilnConfig();

        config.Loader ??= defaults.Loader;
        config.Console ??= defaults.Console;
        config.Logging ??= defaults.Logging;
        config.MonoDebugger ??= defaults.MonoDebugger;
        config.Unity ??= defaults.Unity;
        config.Il2Cpp ??= defaults.Il2Cpp;

        config.Loader.HostFxrPath ??= "";
        config.Unity.VersionOverride ??= "";
        config.Unity.MonoSearchPath ??= "";
        config.Il2Cpp.ObfuscationRegex ??= "";
        config.Il2Cpp.DumperVersion ??= "";

        if (!Enum.IsDefined(config.Loader.HarmonyVerbosity))
            config.Loader.HarmonyVerbosity = defaults.Loader.HarmonyVerbosity;
        if (config.Logging.MaxFiles < 0)
            config.Logging.MaxFiles = 0;
        if (string.IsNullOrWhiteSpace(config.MonoDebugger.Address))
            config.MonoDebugger.Address = defaults.MonoDebugger.Address;
        if (config.MonoDebugger.Port is < 1 or > ushort.MaxValue)
            config.MonoDebugger.Port = defaults.MonoDebugger.Port;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TomletJustification)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = TomletJustification)]
    private static KilnConfig Parse(string text)
        => TomletMain.To<KilnConfig>(new TomlParser().Parse(text)) ?? new KilnConfig();

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TomletJustification)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = TomletJustification)]
    private static string Serialise(KilnConfig config, bool forHandoff)
        => forHandoff ? config.ToHandoff() : TomletMain.TomlStringFrom(config);
}
