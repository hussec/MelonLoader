#if LINUX || OSX
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Entry;

/// <summary>
/// The environment variables that got this library into the process. Once the game has been
/// recognised they are cleaned up, so the helper programs a game launches (crash reporters,
/// browsers, shells) are not preloaded as well.
/// </summary>
internal static class PreloadEnvironment
{
#if OSX
    private const string PreloadVariable = "DYLD_INSERT_LIBRARIES";
    private const string SearchPathVariable = "DYLD_LIBRARY_PATH";
    private static readonly char[] PreloadSeparators = [':'];
#else
    private const string PreloadVariable = "LD_PRELOAD";
    private const string SearchPathVariable = "LD_LIBRARY_PATH";
    // The dynamic linker accepts either separator in LD_PRELOAD.
    private static readonly char[] PreloadSeparators = [':', ' '];
#endif

    public static void RemoveSelf(string libraryPath)
    {
        string libraryFile = Path.GetFileName(libraryPath);
        string? libraryFolder = Path.GetDirectoryName(libraryPath);

        string? preload = Environment.GetEnvironmentVariable(PreloadVariable);
        if (!string.IsNullOrEmpty(preload))
        {
            IEnumerable<string> others = preload
                .Split(PreloadSeparators, StringSplitOptions.RemoveEmptyEntries)
                .Where(entry => Path.GetFileName(entry) != libraryFile);
            ProcessEnvironment.Set(PreloadVariable, string.Join(':', others));
        }

        // The usual way to preload by bare file name is to add the game folder to the library
        // search path; that entry has served its purpose too.
        string? searchPath = Environment.GetEnvironmentVariable(SearchPathVariable);
        if (!string.IsNullOrEmpty(searchPath) && libraryFolder != null)
        {
            IEnumerable<string> others = searchPath
                .Split(':', StringSplitOptions.RemoveEmptyEntries)
                .Where(entry => !SameFolder(entry, libraryFolder));
            ProcessEnvironment.Set(SearchPathVariable, string.Join(':', others));
        }
    }

    private static bool SameFolder(string entry, string folder)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(entry)) == Path.TrimEndingDirectorySeparator(folder);
        }
        catch
        {
            return false;
        }
    }
}
#endif
