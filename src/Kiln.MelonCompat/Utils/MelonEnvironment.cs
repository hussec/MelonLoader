using System.IO;
using Kiln;

namespace MelonLoader.Utils;

/// <summary>
/// Where things are on disk, in MelonLoader's vocabulary. Every value is read from <c>Kiln.Paths</c>;
/// "MelonLoader" folders are the matching folders of the Kiln installation.
/// </summary>
public static class MelonEnvironment
{
    public static bool IsDotnetRuntime => Platform.IsIl2Cpp;
    public static bool IsMonoRuntime => Platform.IsMono;

    /// <summary>The folder that holds Mods, Plugins, UserData and the Kiln folder.</summary>
    public static string MelonBaseDirectory => Paths.BaseDirectory;

    public static string GameExecutablePath => Paths.GameExecutable;
    public static string GameExecutableName => Paths.GameExecutableName;
    public static string GameRootDirectory => Paths.GameDirectory;

    /// <summary>Kiln's home folder, which takes the place of the "MelonLoader" folder.</summary>
    public static string MelonLoaderDirectory => Paths.HomeDirectory;

    public static string DependenciesDirectory => Paths.DependenciesDirectory;
    public static string MelonLoaderLogsDirectory => Paths.LogsDirectory;

    /// <summary>The folder of the managed runtime in use (Kiln/net35 or Kiln/net6).</summary>
    public static string OurRuntimeDirectory => Paths.RuntimeDirectory;

    /// <summary>Where Kiln keeps its engine modules, the counterpart of MelonLoader's support modules.</summary>
    public static string SupportModuleDirectory => Path.Combine(Paths.DependenciesDirectory, "Engine");

    /// <summary>Where Kiln keeps extensions such as this compatibility layer.</summary>
    public static string CompatibilityLayerDirectory => Path.Combine(Paths.RuntimeDirectory, "Extensions");

    public static string Il2CppAssemblyGeneratorDirectory => Path.Combine(Paths.DependenciesDirectory, "Il2CppGenerator");

    /// <summary>
    /// MelonLoader ships patched Mono class libraries here. Kiln does not; the path is the game's own
    /// managed folder, which is where a mod looking for the running class libraries will find them.
    /// </summary>
    public static string MelonManagedDirectory => Paths.GameManagedDirectory;

    public static string Il2CppAssembliesDirectory => Paths.InteropAssembliesDirectory;

    public static string ModsDirectory => Paths.ModsDirectory;
    public static string PluginsDirectory => Paths.PluginsDirectory;
    public static string UserLibsDirectory => Paths.UserLibsDirectory;
    public static string UserDataDirectory => Paths.UserDataDirectory;

    public static string UnityGameDataDirectory => Paths.GameDataDirectory;
    public static string UnityGameManagedDirectory => Paths.GameManagedDirectory;
    public static string Il2CppDataDirectory => Paths.Il2CppDataDirectory;
    public static string UnityPlayerPath => Paths.UnityPlayerLibrary;
    public static string Il2CppGameAssemblyPath => Paths.GameAssemblyLibrary;
}
