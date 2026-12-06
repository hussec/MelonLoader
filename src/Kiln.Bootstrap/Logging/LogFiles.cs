using System.Buffers;
using System.Globalization;
using System.Text;

namespace Kiln.Bootstrap.Logging;

/// <summary>
/// The log on disk: Kiln/Latest.log, replaced on every launch, and a dated copy in Kiln/Logs.
/// Every line is written straight through so a crash loses nothing.
/// </summary>
internal sealed class LogFiles
{
    private const string LatestName = "Latest.log";
    private const string ArchiveFolder = "Logs";
    private const string Extension = ".log";

    private static readonly byte[] LineEnd = Encoding.UTF8.GetBytes(Environment.NewLine);

    private readonly List<FileStream> _files = [];

    public bool Any => _files.Count != 0;

    /// <summary>
    /// Opens both files under <paramref name="homeDirectory"/>. Whatever goes wrong is described
    /// in <paramref name="problems"/>; logging carries on with whichever files could be opened.
    /// </summary>
    public static LogFiles Open(string homeDirectory, int maxFiles, List<string> problems)
    {
        var log = new LogFiles();
        string archive = Path.Combine(homeDirectory, ArchiveFolder);

        try
        {
            Directory.CreateDirectory(archive);
            if (maxFiles > 0)
                Prune(archive, maxFiles - 1, problems);

            log.TryOpen(UniqueArchivePath(archive), problems);
        }
        catch (Exception problem)
        {
            problems.Add($"The log folder '{archive}' is unusable: {problem.Message}");
        }

        log.TryOpen(Path.Combine(homeDirectory, LatestName), problems);
        return log;
    }

    public void WriteLine(ReadOnlySpan<char> line)
    {
        if (_files.Count == 0)
            return;

        byte[] buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(line.Length) + LineEnd.Length);
        int length = Encoding.UTF8.GetBytes(line, buffer);
        LineEnd.CopyTo(buffer, length);
        length += LineEnd.Length;

        for (int i = _files.Count - 1; i >= 0; i--)
        {
            try
            {
                _files[i].Write(buffer, 0, length);
            }
            catch (IOException)
            {
                // A full disk or a vanished drive must not take the game down with it.
                _files.RemoveAt(i);
            }
        }

        ArrayPool<byte>.Shared.Return(buffer);
    }

    private void TryOpen(string path, List<string> problems)
    {
        try
        {
            // No buffering: each line reaches the operating system as soon as it is written.
            _files.Add(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete, bufferSize: 0));
        }
        catch (Exception problem)
        {
            problems.Add($"The log file '{path}' could not be opened (is the game already running?): {problem.Message}");
        }
    }

    private static string UniqueArchivePath(string folder)
    {
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        string path = Path.Combine(folder, stamp + Extension);
        for (int attempt = 2; File.Exists(path); attempt++)
            path = Path.Combine(folder, $"{stamp}_{attempt}{Extension}");
        return path;
    }

    /// <summary>Deletes the oldest logs until at most <paramref name="keep"/> remain.</summary>
    private static void Prune(string folder, int keep, List<string> problems)
    {
        FileInfo[] logs = new DirectoryInfo(folder).GetFiles("*" + Extension, SearchOption.TopDirectoryOnly);
        Array.Sort(logs, (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));

        for (int i = 0; i < logs.Length - keep; i++)
        {
            try
            {
                logs[i].Delete();
            }
            catch (Exception problem)
            {
                problems.Add($"The old log '{logs[i].Name}' could not be deleted: {problem.Message}");
            }
        }
    }
}
