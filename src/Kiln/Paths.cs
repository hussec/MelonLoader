using System;
using System.Diagnostics;
using System.IO;
using Kiln.Hosting;
#if OSX
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace Kiln;

/// <summary>
/// Where everything lives. All values are absolute. Directories under the base directory may not exist
/// until Kiln has created them during start-up.
/// </summary>
public static class Paths
{
    /// <summary>Folder that holds Mods, Plugins, UserData and Kiln itself. Normally the game folder.</summary>
    public static string BaseDirectory { get; private set; }

    /// <summary>The <c>Kiln</c> folder: runtime files, dependencies and logs.</summary>
    public static string HomeDirectory { get; private set; }

    /// <summary>The folder holding the build of Kiln.dll that is currently running.</summary>
    public static string RuntimeDirectory { get; private set; }

    public static string DependenciesDirectory { get; private set; }
    public static string LogsDirectory { get; private set; }

    /// <summary>Generated interop assemblies for Il2Cpp games.</summary>
    public static string InteropAssembliesDirectory { get; private set; }

    public static string ModsDirectory { get; private set; }
    public static string PluginsDirectory { get; private set; }

    /// <summary>Shared libraries (managed or native) that addons depend on.</summary>
    public static string UserLibsDirectory { get; private set; }

    /// <summary>Settings and any other files addons keep for the user.</summary>
    public static string UserDataDirectory { get; private set; }

    /// <summary>The game's executable. On macOS this is the binary inside the app bundle.</summary>
    public static string GameExecutable { get; private set; }

    /// <summary>The game's install folder. On macOS this is the <c>.app</c> bundle.</summary>
    public static string GameDirectory { get; private set; }

    /// <summary>Executable name without its extension, which Unity also uses to name the data folder.</summary>
    public static string GameExecutableName { get; private set; }

    /// <summary>Unity's <c>&lt;Game&gt;_Data</c> folder.</summary>
    public static string GameDataDirectory { get; private set; }

    /// <summary>The game's own managed assemblies (Mono games).</summary>
    public static string GameManagedDirectory { get; private set; }

    public static string Il2CppDataDirectory { get; private set; }

    /// <summary>Full path of the UnityPlayer library, or null when the player is linked into the executable.</summary>
    public static string UnityPlayerLibrary { get; private set; }

    /// <summary>Full path of GameAssembly (Il2Cpp games), or null.</summary>
    public static string GameAssemblyLibrary { get; private set; }

    internal static void Initialise(KilnConfig config)
    {
        GameExecutable = LocateExecutable();
        GameExecutableName = Path.GetFileNameWithoutExtension(GameExecutable);
        var executableFolder = Path.GetDirectoryName(GameExecutable);

#if OSX
        // <Game>.app/Contents/MacOS/<binary>
        GameDirectory = Path.GetDirectoryName(Path.GetDirectoryName(executableFolder));
        GameDataDirectory = Join(GameDirectory, "Contents", "Resources", "Data");
        var libraryFolder = Join(GameDirectory, "Contents", "Frameworks");
#else
        GameDirectory = executableFolder;
        GameDataDirectory = Path.Combine(GameDirectory, GameExecutableName + "_Data");
        if (!Directory.Exists(GameDataDirectory) && Directory.Exists(Path.Combine(GameDirectory, "Data")))
            GameDataDirectory = Path.Combine(GameDirectory, "Data");
        var libraryFolder = GameDirectory;
#endif

        GameManagedDirectory = Path.Combine(GameDataDirectory, "Managed");
        Il2CppDataDirectory = Path.Combine(GameDataDirectory, "il2cpp_data");
        UnityPlayerLibrary = LocateLibrary("UnityPlayer", libraryFolder);
        GameAssemblyLibrary = LocateLibrary("GameAssembly", libraryFolder);

        // The bootstrap always supplies the base directory; the fallback only matters for tools and tests.
        if (!string.IsNullOrEmpty(config.BaseDirectory))
            BaseDirectory = Path.GetFullPath(config.BaseDirectory);
        else
            BaseDirectory = Platform.IsMacOS ? Path.GetDirectoryName(GameDirectory) : GameDirectory;

        HomeDirectory = Path.Combine(BaseDirectory, Bridge.HomeFolder);
        RuntimeDirectory = Path.Combine(HomeDirectory, Platform.IsIl2Cpp ? Bridge.CoreClrFolder : Bridge.MonoFolder);
        DependenciesDirectory = Path.Combine(HomeDirectory, "Dependencies");
        LogsDirectory = Path.Combine(HomeDirectory, "Logs");
        InteropAssembliesDirectory = Path.Combine(HomeDirectory, "Il2CppAssemblies");

        ModsDirectory = Path.Combine(BaseDirectory, "Mods");
        PluginsDirectory = Path.Combine(BaseDirectory, "Plugins");
        UserLibsDirectory = Path.Combine(BaseDirectory, "UserLibs");
        UserDataDirectory = Path.Combine(BaseDirectory, "UserData");

        foreach (var folder in new[] { ModsDirectory, PluginsDirectory, UserLibsDirectory, UserDataDirectory })
            EnsureDirectory(folder);
    }

    /// <summary><see cref="Path.Combine(string, string)"/> for any number of parts (the 3.5 profile only has the two-part form).</summary>
    public static string Join(params string[] parts)
    {
        if (parts == null || parts.Length == 0)
            return "";

        var result = parts[0];
        for (var i = 1; i < parts.Length; i++)
            result = Path.Combine(result, parts[i]);
        return result;
    }

    internal static bool EnsureDirectory(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);
            return true;
        }
        catch
        {
            // A read-only install is survivable; whoever needs the folder reports the real problem.
            return false;
        }
    }

    private static string LocateLibrary(string name, string conventionalFolder)
    {
#if !OSX
        // Prefer what is actually mapped into the process: it cannot be wrong. Not on macOS, where
        // the runtimes' own module lists are slow or wrong until the loader has repaired them, and
        // an application bundle always keeps its libraries in the same place anyway.
        try
        {
            foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
            {
                var file = module.FileName;
                if (!string.IsNullOrEmpty(file)
                    && Path.GetFileNameWithoutExtension(file).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return file;
            }
        }
        catch
        {
            // Module enumeration is unreliable on some Mono builds; fall through to the usual locations.
        }
#endif

#if WINDOWS
        var candidates = new[] { name + ".dll" };
#elif OSX
        var candidates = new[] { name + ".dylib", "lib" + name + ".dylib" };
#else
        var candidates = new[] { name + ".so", "lib" + name + ".so" };
#endif

        foreach (var candidate in candidates)
        {
            var path = Path.Combine(conventionalFolder, candidate);
            if (File.Exists(path))
                return path;
        }

        return null;
    }

#if OSX
    [DllImport("/usr/lib/libSystem.B.dylib")]
    private static extern int _NSGetExecutablePath([Out] byte[] buffer, ref uint size);

    private static string LocateExecutable()
    {
        // Under an embedded Mono the "main module" can be the runtime rather than the game; dyld always knows.
        uint size = 1024;
        var buffer = new byte[size];
        if (_NSGetExecutablePath(buffer, ref size) != 0)
        {
            buffer = new byte[size];
            if (_NSGetExecutablePath(buffer, ref size) != 0)
                throw new IOException("macOS would not report the path of the running executable.");
        }

        var length = Array.IndexOf(buffer, (byte)0);
        if (length < 0)
            length = buffer.Length;
        return Path.GetFullPath(Encoding.UTF8.GetString(buffer, 0, length));
    }
#else
    private static string LocateExecutable()
        => Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName);
#endif
}
