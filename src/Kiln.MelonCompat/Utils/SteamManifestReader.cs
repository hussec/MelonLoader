using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MelonLoader.Utils;

/// <summary>Looks a game up in the local Steam library. Windows only; null everywhere else, Wine included.</summary>
public static class SteamManifestReader
{
    private static readonly Regex InstallDir = new Regex("\"installdir\"\\s+\"(.+)\"");
    private static readonly Regex LibraryEntry = new Regex("\"(?:\\d+|path)\"\\s+\"(.+)\"");

    /// <summary>
    /// The value of <c>installdir</c> from the app's manifest: the game's folder name under
    /// <c>steamapps/common</c>, not a full path. That is what MelonLoader returns, so it is kept.
    /// </summary>
    public static string GetInstallPathFromAppId(string appid)
    {
        if (string.IsNullOrEmpty(appid) || !MelonUtils.IsWindows || MelonUtils.IsUnderWineOrSteamProton())
            return null;

        string steam = SteamFolder();
        if (string.IsNullOrEmpty(steam))
            return null;

        string library = Path.Combine(steam, "steamapps");
        if (!Directory.Exists(library))
            return null;

        string manifest = "appmanifest_" + appid + ".acf";
        string found = InstallDirFrom(Path.Combine(library, manifest));
        if (!string.IsNullOrEmpty(found))
            return found;

        // Not in Steam's own library: try the others it knows about.
        string index = Path.Combine(library, "libraryfolders.vdf");
        if (!File.Exists(index))
            return null;

        foreach (string line in File.ReadAllLines(index))
        {
            Match entry = LibraryEntry.Match(line);
            if (!entry.Success)
                continue;

            string other = Path.Combine(entry.Groups[1].Value.Replace("\\\\", "\\"), "steamapps");
            if (!Directory.Exists(other))
                continue;

            found = InstallDirFrom(Path.Combine(other, manifest));
            if (!string.IsNullOrEmpty(found))
                return found;
        }

        return null;
    }

    private static string InstallDirFrom(string manifestPath)
    {
        if (!File.Exists(manifestPath))
            return null;

        foreach (string line in File.ReadAllLines(manifestPath))
        {
            Match match = InstallDir.Match(line);
            if (match.Success)
                return match.Groups[1].Value;
        }
        return null;
    }

    // Only reached on Windows: GetInstallPathFromAppId turns every other platform away first.
#pragma warning disable CA1416
    private static string SteamFolder()
    {
        try
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Wow6432Node\\Valve\\Steam")
                                  ?? Registry.LocalMachine.OpenSubKey("SOFTWARE\\Valve\\Steam"))
                return key?.GetValue("InstallPath")?.ToString();
        }
        catch (Exception)
        {
            return null;
        }
    }
#pragma warning restore CA1416
}
