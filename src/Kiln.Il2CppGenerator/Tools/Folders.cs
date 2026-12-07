using System;
using System.IO;

namespace Kiln.Il2CppGenerator.Tools;

internal static class Folders
{
    /// <summary>Leaves <paramref name="path"/> existing and empty.</summary>
    public static void Recreate(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, true);
        Directory.CreateDirectory(path);
    }

    /// <summary>
    /// Deletes a folder that is no longer needed. Returns false, without throwing, when something still
    /// holds it open: leftovers cost disk space, not correctness, and every run clears them before reuse.
    /// </summary>
    public static bool TryRemove(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
            return true;
        }
        catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
        {
            return false;
        }
    }
}
