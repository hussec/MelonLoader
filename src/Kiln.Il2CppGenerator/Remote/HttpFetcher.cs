using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Remote;

/// <summary>
/// Downloads over HTTP(S). The file is written under a temporary name and only renamed once every byte
/// has arrived, so an interrupted download can never be mistaken for a finished one.
/// </summary>
internal sealed class HttpFetcher : IFileFetcher
{
    /// <summary>Suffix of a download in progress.</summary>
    public const string PartialSuffix = ".part";

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long the transfer may go without receiving anything. A limit on the whole download would punish
    /// slow connections; a limit on silence only catches connections that have actually died.
    /// </summary>
    private static readonly TimeSpan DefaultStallTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(5);

    private readonly Logger _log;
    private readonly Func<HttpMessageHandler> _createHandler;
    private readonly TimeSpan _stallTimeout;

    public HttpFetcher(Logger log)
        : this(log, () => new SocketsHttpHandler { ConnectTimeout = ConnectTimeout }, DefaultStallTimeout)
    {
    }

    /// <summary>For tests: a custom transport and a short patience.</summary>
    internal HttpFetcher(Logger log, Func<HttpMessageHandler> createHandler, TimeSpan stallTimeout)
    {
        _log = log;
        _createHandler = createHandler;
        _stallTimeout = stallTimeout;
    }

    public void Fetch(string address, string destination)
    {
        var partial = destination + PartialSuffix;
        var finished = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            var watch = Stopwatch.StartNew();
            var size = Transfer(address, partial);
            File.Move(partial, destination, true);
            finished = true;
            _log.Info("Downloaded " + Describe.Size(size) + " in " + Describe.Duration(watch.Elapsed) + ".");
        }
        catch (FetchException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new FetchException("the server stopped responding (nothing was received for " + Describe.Duration(_stallTimeout) + ").");
        }
        catch (HttpRequestException problem)
        {
            throw new FetchException("the connection failed (" + Innermost(problem).Message + ").", problem);
        }
        catch (IOException problem)
        {
            throw new FetchException("the transfer was interrupted or the file could not be written (" + problem.Message + ").", problem);
        }
        catch (UnauthorizedAccessException problem)
        {
            throw new FetchException("the file could not be written (" + problem.Message + ").", problem);
        }
        finally
        {
            if (!finished)
                DiscardPartial(partial);
        }
    }

    private long Transfer(string address, string partial)
    {
        using var client = new HttpClient(_createHandler(), true)
        {
            // The watchdog below is the only clock; the client's own limit would cut large files short.
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(KilnInfo.Name + "/" + KilnInfo.VersionText);

        using var watchdog = new CancellationTokenSource(_stallTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        using var response = client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, watchdog.Token).GetAwaiter().GetResult();

        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new FetchException("the server has no such file (HTTP 404).");
        if (!response.IsSuccessStatusCode)
            throw new FetchException("the server answered HTTP " + (int)response.StatusCode + " " + response.ReasonPhrase + ".");

        var expected = response.Content.Headers.ContentLength;
        long received = 0;
        var lastReport = Stopwatch.StartNew();
        var buffer = new byte[128 * 1024];

        using (var body = response.Content.ReadAsStreamAsync(watchdog.Token).GetAwaiter().GetResult())
        using (var file = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            while (true)
            {
                watchdog.CancelAfter(_stallTimeout);
                var count = body.ReadAsync(buffer, 0, buffer.Length, watchdog.Token).GetAwaiter().GetResult();
                if (count == 0)
                    break;

                file.Write(buffer, 0, count);
                received += count;

                if (lastReport.Elapsed >= ProgressInterval)
                {
                    lastReport.Restart();
                    _log.Info(expected.HasValue
                        ? "  " + Describe.Size(received) + " of " + Describe.Size(expected.Value) + "..."
                        : "  " + Describe.Size(received) + "...");
                }
            }
        }

        if (received == 0)
            throw new FetchException("the server sent an empty file.");
        if (expected.HasValue && expected.Value != received)
            throw new FetchException("the download stopped after " + Describe.Size(received) + " of " + Describe.Size(expected.Value) + ".");

        return received;
    }

    private void DiscardPartial(string partial)
    {
        try
        {
            if (File.Exists(partial))
                File.Delete(partial);
        }
        catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
        {
            // Harmless: the next attempt overwrites it, and nothing ever reads a .part file.
            _log.Debug("Could not remove " + partial + ": " + problem.Message);
        }
    }

    private static Exception Innermost(Exception problem)
    {
        while (problem.InnerException != null)
            problem = problem.InnerException;
        return problem;
    }
}
