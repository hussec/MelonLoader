using Kiln.Bootstrap.Logging;
using Kiln.Hosting;

namespace Kiln.Bootstrap.Runtime.CoreClr;

/// <summary>A hostfxr library that might be able to start the runtime Kiln needs.</summary>
/// <param name="HostFxrPath">The library itself.</param>
/// <param name="DotnetRoot">The installation it belongs to, when that is known rather than left for the host to work out.</param>
/// <param name="Origin">How it was found, for the log.</param>
internal sealed record DotnetCandidate(string HostFxrPath, string? DotnetRoot, string Origin);

/// <summary>Finds .NET installations, most specific first.</summary>
internal static class DotnetLocator
{
    private const string PortableFolder = "dotnet";
    private const string RootVariable = "DOTNET_ROOT";

#if WINDOWS
    private const string HostFxrFile = "hostfxr.dll";
#elif OSX
    private const string HostFxrFile = "libhostfxr.dylib";
#else
    private const string HostFxrFile = "libhostfxr.so";
#endif

    /// <summary>
    /// Yields candidates in the order they should be tried: the user's explicit choice, a
    /// runtime shipped next to the game, one next to the mods, one inside the Kiln folder, the
    /// installation named by DOTNET_ROOT, and finally whatever is registered on the machine.
    /// </summary>
    public static IEnumerable<DotnetCandidate> Candidates()
    {
        KilnConfig config = KilnConfig.Active;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        string configured = config.Loader.HostFxrPath;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            DotnetCandidate? chosen = File.Exists(configured)
                ? FromLibrary(Path.GetFullPath(configured), "loader.hostfxr_path")
                : InFolder(configured, "loader.hostfxr_path");

            if (chosen == null)
                Log.Warning($"loader.hostfxr_path is set to '{configured}', but no {HostFxrFile} was found there. Searching the usual places instead.");
            else if (seen.Add(chosen.HostFxrPath))
                yield return chosen;
        }

        (string Folder, string Origin)[] portable =
        [
            (Path.Combine(GameInfo.GameDirectory, PortableFolder), "the game folder"),
            (Path.Combine(config.BaseDirectory, PortableFolder), "the base folder"),
            (Path.Combine(config.BaseDirectory, Bridge.HomeFolder, "Dependencies", PortableFolder), "the Kiln folder"),
        ];

        foreach ((string folder, string origin) in portable)
        {
            DotnetCandidate? found = InFolder(folder, origin);
            if (found != null && seen.Add(found.HostFxrPath))
                yield return found;
        }

        // The system look-up below consults this variable as well. Trying it here first keeps
        // the log truthful about where the runtime came from, and still leaves the machine-wide
        // installation as a fallback when the variable points at something unusable.
        string? fromEnvironment = Environment.GetEnvironmentVariable(RootVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            DotnetCandidate? found = InFolder(fromEnvironment, $"the {RootVariable} variable");
            if (found != null && seen.Add(found.HostFxrPath))
                yield return found;
        }

        string? installed = HostFxr.FindInstalled();
        if (!string.IsNullOrEmpty(installed) && File.Exists(installed) && seen.Add(installed))
            yield return new DotnetCandidate(installed, null, "the system installation");
    }

    /// <summary>Looks for hostfxr inside a .NET installation folder.</summary>
    private static DotnetCandidate? InFolder(string root, string origin)
    {
        try
        {
            if (!Directory.Exists(root))
                return null;

            root = Path.GetFullPath(root);

            // The standard layout is <root>/host/fxr/<version>/; the newest version wins.
            string versions = Path.Combine(root, "host", "fxr");
            if (Directory.Exists(versions))
            {
                string? newest = Directory.EnumerateDirectories(versions)
                    .Where(folder => File.Exists(Path.Combine(folder, HostFxrFile)))
                    .OrderByDescending(folder => ParseVersion(Path.GetFileName(folder)))
                    .FirstOrDefault();
                if (newest != null)
                    return new DotnetCandidate(Path.Combine(newest, HostFxrFile), root, origin);
            }

            // Anything else the user has pointed at: take the library wherever it sits.
            string? loose = Directory.EnumerateFiles(root, HostFxrFile, SearchOption.AllDirectories).FirstOrDefault();
            return loose == null ? null : FromLibrary(loose, origin);
        }
        catch (Exception problem)
        {
            Log.Detail($"'{root}' could not be searched for a .NET runtime: {problem.Message}");
            return null;
        }
    }

    private static DotnetCandidate FromLibrary(string hostFxrPath, string origin)
    {
        // <root>/host/fxr/<version>/hostfxr: three folders up is the installation, if it is laid out that way.
        DirectoryInfo? fxr = Directory.GetParent(hostFxrPath)?.Parent;
        DirectoryInfo? host = fxr?.Parent;
        bool standard = fxr?.Name == "fxr" && host?.Name == "host" && host.Parent != null;
        return new DotnetCandidate(hostFxrPath, standard ? host!.Parent!.FullName : null, origin);
    }

    /// <summary>Folder names such as "6.0.36" or "9.0.0-rc.1.24431.7"; anything unparsable sorts last.</summary>
    private static Version ParseVersion(string folderName)
    {
        int suffix = folderName.IndexOf('-');
        string numeric = suffix < 0 ? folderName : folderName[..suffix];
        return Version.TryParse(numeric, out Version? version) ? version : new Version(0, 0);
    }
}
