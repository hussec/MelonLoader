using System;
using System.IO;
using System.IO.Compression;

namespace Kiln.Il2CppGenerator.Tools;

/// <summary>
/// Unpacks zip archives. Contents are extracted beside the destination first and swapped in when
/// complete, so a folder that exists is always a folder that was fully unpacked.
/// </summary>
internal static class Archive
{
    private const string WorkSuffix = ".unpacking";

    /// <summary>Extracts the whole archive, keeping its folder structure.</summary>
    public static void Unpack(string archive, string destination)
    {
        Stage(archive, destination, work => ZipFile.ExtractToDirectory(archive, work));
    }

    /// <summary>
    /// Extracts only the <c>.dll</c> files, all into one folder whatever folders the archive used.
    /// Mirrors differ in whether they wrap the libraries in a directory, and Il2CppInterop wants them flat.
    /// Returns how many were extracted.
    /// </summary>
    public static int UnpackLibraries(string archive, string destination)
    {
        var count = 0;
        Stage(archive, destination, work =>
        {
            using var zip = ZipFile.OpenRead(archive);
            foreach (var entry in zip.Entries)
            {
                // Entry.Name is the last path segment only, which also keeps hostile "../" paths inside the folder.
                if (entry.Name.Length == 0 || !entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    continue;

                entry.ExtractToFile(Path.Combine(work, entry.Name), true);
                count++;
            }
        });
        return count;
    }

    private static void Stage(string archive, string destination, Action<string> extractInto)
    {
        var work = destination + WorkSuffix;
        Folders.Recreate(work);
        try
        {
            extractInto(work);
        }
        catch (Exception problem) when (problem is InvalidDataException || problem is IOException || problem is UnauthorizedAccessException)
        {
            Folders.TryRemove(work);
            throw new GeneratorFailure(
                archive + " could not be unpacked: " + problem.Message,
                "The file is probably incomplete or is not a zip archive. Delete it and start the game again so a fresh copy is fetched, or replace it with a good one.",
                problem);
        }

        if (Directory.Exists(destination))
            Directory.Delete(destination, true);
        Directory.Move(work, destination);
    }
}
