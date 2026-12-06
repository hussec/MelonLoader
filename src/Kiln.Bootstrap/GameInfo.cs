namespace Kiln.Bootstrap;

/// <summary>What the bootstrap knows about itself and the process it was loaded into.</summary>
internal static class GameInfo
{
    /// <summary>The handle the managed core uses to find the exported functions of this library.</summary>
    public static nint BootstrapHandle { get; private set; }

    public static string ExecutablePath { get; private set; } = "";

    /// <summary>Folder containing the game executable.</summary>
    public static string GameDirectory { get; private set; } = "";

    /// <summary>Unity's data folder for this player.</summary>
    public static string DataDirectory { get; private set; } = "";

    /// <summary>Where Mods, Plugins, UserData and the Kiln folder live unless a launch option says otherwise.</summary>
    public static string InstallDirectory { get; private set; } = "";

    /// <summary>
    /// Records the paths of the current process and reports whether it looks like a Unity player.
    /// The bootstrap is also loaded into launchers, shells and crash handlers; the data folder a
    /// player cannot start without is what tells them apart.
    /// </summary>
    public static bool Identify(nint bootstrapHandle)
    {
        string? executable = Environment.ProcessPath;
        string? directory = Path.GetDirectoryName(executable);
        if (string.IsNullOrEmpty(executable) || string.IsNullOrEmpty(directory))
            return false;

        BootstrapHandle = bootstrapHandle;
        ExecutablePath = executable;
        GameDirectory = directory;

#if OSX
        // <Game>.app/Contents/MacOS/<binary>: the data sits beside it in Contents/Resources,
        // and the loader is installed next to the bundle rather than inside it.
        string contents = Path.GetDirectoryName(directory) ?? directory;
        string bundle = Path.GetDirectoryName(contents) ?? contents;
        DataDirectory = Path.Combine(contents, "Resources", "Data");
        InstallDirectory = Path.GetDirectoryName(bundle) ?? bundle;
#else
        DataDirectory = Path.Combine(directory, Path.GetFileNameWithoutExtension(executable) + "_Data");
        if (!Directory.Exists(DataDirectory))
            DataDirectory = Path.Combine(directory, "Data");
        InstallDirectory = directory;
#endif

        return Directory.Exists(DataDirectory);
    }
}
