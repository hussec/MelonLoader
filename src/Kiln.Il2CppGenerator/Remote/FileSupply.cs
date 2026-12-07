using System;
using System.IO;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Remote;

/// <summary>Something that can copy a remote file to disk.</summary>
internal interface IFileFetcher
{
    /// <summary>Downloads <paramref name="address"/> to <paramref name="destination"/>, or throws <see cref="FetchException"/>.</summary>
    void Fetch(string address, string destination);
}

/// <summary>Why a download did not complete, phrased for the user.</summary>
internal sealed class FetchException : Exception
{
    public FetchException(string message, Exception cause = null) : base(message, cause) { }
}

/// <summary>
/// The one doorway through which remote files arrive. A cached copy always wins; offline mode never
/// gets as far as a fetcher, because none is ever created for it.
/// </summary>
internal sealed class FileSupply
{
    private readonly bool _offline;
    private readonly Func<IFileFetcher> _createFetcher;
    private readonly Logger _log;
    private readonly string _configFile;
    private IFileFetcher _fetcher;

    /// <param name="createFetcher">Called at most once, on the first real download. Ignored when offline.</param>
    public FileSupply(bool offline, Func<IFileFetcher> createFetcher, Logger log, string configFile)
    {
        _offline = offline;
        _createFetcher = createFetcher;
        _log = log;
        _configFile = configFile;
    }

    /// <summary>Makes sure <paramref name="file"/> exists at its destination, downloading it if that is allowed.</summary>
    public void Ensure(RemoteFile file)
    {
        if (File.Exists(file.Destination))
        {
            _log.Debug("Using the cached copy of " + file.Description + " at " + file.Destination);
            return;
        }

        if (_offline)
        {
            throw new GeneratorFailure(
                file.Description + " is needed but is not in the cache, and offline mode (il2cpp.offline) forbids downloading it.",
                "On a computer with internet access, download " + file.Address + " and save it as " + file.Destination
                + ". Alternatively, turn il2cpp.offline off in UserData/" + KilnConfig.FileName + " and start the game again.");
        }

        _log.Info("Downloading " + file.Description + " from " + file.Address);
        try
        {
            _fetcher ??= _createFetcher();
            _fetcher.Fetch(file.Address, file.Destination);
        }
        catch (FetchException problem)
        {
            throw new GeneratorFailure(
                "Could not download " + file.Description + ": " + problem.Message,
                "Check the internet connection and start the game again. You can also download " + file.Address
                + " yourself and save it as " + file.Destination + ". The address is set in " + _configFile + ".",
                problem.InnerException);
        }
    }
}
