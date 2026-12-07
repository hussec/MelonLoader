using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Kiln.Il2CppGenerator.Remote;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>
/// The HTTP downloader against a server on this machine. This exercises the real transfer code
/// (temporary file, length check, stall detection, clean-up) without leaving the loopback interface.
/// </summary>
internal static class DownloadTests
{
    internal static void Run()
    {
        Check.Section("Downloading (loopback server)");

        var folder = Path.Combine(Program.Sandbox, "downloads");
        Directory.CreateDirectory(folder);

        var payload = new byte[300_000];
        new Random(7).NextBytes(payload);
        using var release = new ManualResetEventSlim(false);

        using var server = new LocalServer(context =>
        {
            var response = context.Response;
            switch (context.Request.Url.AbsolutePath)
            {
                case "/good.bin":
                    response.ContentLength64 = payload.Length;
                    response.OutputStream.Write(payload, 0, payload.Length);
                    response.Close();
                    break;

                case "/moved.bin":
                    response.Redirect("/good.bin");
                    response.Close();
                    break;

                case "/empty.bin":
                    response.ContentLength64 = 0;
                    response.Close();
                    break;

                case "/cut-short.bin":
                    // Promise more than is sent, then drop the connection.
                    response.ContentLength64 = payload.Length;
                    response.OutputStream.Write(payload, 0, 1000);
                    response.OutputStream.Flush();
                    response.Abort();
                    break;

                case "/stalls.bin":
                    response.ContentLength64 = payload.Length;
                    response.OutputStream.Write(payload, 0, 1000);
                    response.OutputStream.Flush();
                    release.Wait(TimeSpan.FromSeconds(20));
                    response.Abort();
                    break;

                case "/forbidden.bin":
                    response.StatusCode = 403;
                    response.Close();
                    break;

                default:
                    response.StatusCode = 404;
                    response.Close();
                    break;
            }
        });

        // The transport ignores any proxy settings of the machine running the tests: this must stay local.
        var fetcher = new HttpFetcher(new Logger("Il2CppGenerator"), () => new SocketsHttpHandler { UseProxy = false }, TimeSpan.FromSeconds(1.5));

        var good = Path.Combine(folder, "nested", "good.bin");
        fetcher.Fetch(server.Address + "good.bin", good);
        Check.That(File.Exists(good) && AreEqual(payload, File.ReadAllBytes(good)), "a file arrives complete and byte-for-byte identical");
        Check.That(!File.Exists(good + HttpFetcher.PartialSuffix), "...and the temporary file is gone");

        File.WriteAllText(good, "stale");
        fetcher.Fetch(server.Address + "good.bin", good);
        Check.That(AreEqual(payload, File.ReadAllBytes(good)), "an existing file is replaced by the fresh download");

        var moved = Path.Combine(folder, "moved.bin");
        fetcher.Fetch(server.Address + "moved.bin", moved);
        Check.That(AreEqual(payload, File.ReadAllBytes(moved)), "a redirect is followed");

        ExpectFailure(fetcher, server.Address + "missing.bin", Path.Combine(folder, "missing.bin"), "HTTP 404", "a missing file");
        ExpectFailure(fetcher, server.Address + "forbidden.bin", Path.Combine(folder, "forbidden.bin"), "HTTP 403", "a refused request");
        ExpectFailure(fetcher, server.Address + "empty.bin", Path.Combine(folder, "empty.bin"), "empty file", "an empty response");
        ExpectFailure(fetcher, server.Address + "cut-short.bin", Path.Combine(folder, "cut-short.bin"), null, "a connection dropped part-way");

        var started = DateTime.UtcNow;
        ExpectFailure(fetcher, server.Address + "stalls.bin", Path.Combine(folder, "stalls.bin"), "stopped responding", "a server that goes silent");
        Check.That(DateTime.UtcNow - started < TimeSpan.FromSeconds(10), "...and the silence is noticed promptly rather than waited out");
        release.Set();

        var closedPort = LocalServer.FreePort();
        ExpectFailure(fetcher, "http://127.0.0.1:" + closedPort + "/x.bin", Path.Combine(folder, "refused.bin"), "connection failed", "a server that is not there");
    }

    private static void ExpectFailure(HttpFetcher fetcher, string address, string destination, string expectedText, string what)
    {
        try
        {
            fetcher.Fetch(address, destination);
            Check.That(false, what + " is reported as a failure (nothing was thrown)");
        }
        catch (FetchException failure)
        {
            Check.That(true, what + " is reported as a failure: \"" + failure.Message + "\"");
            if (expectedText != null)
                Check.Contains(failure.Message, expectedText, "...with a reason a person can act on");
        }
        catch (Exception other)
        {
            Check.That(false, what + " is reported as a failure (threw " + other.GetType().Name + ": " + other.Message + ")");
        }

        Check.That(!File.Exists(destination) && !File.Exists(destination + HttpFetcher.PartialSuffix), "...leaving neither a file nor a partial file behind");
    }

    private static bool AreEqual(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);

    /// <summary>A minimal HTTP server bound to the loopback interface.</summary>
    private sealed class LocalServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();

        public string Address { get; }

        public LocalServer(Action<HttpListenerContext> handle)
        {
            Address = "http://127.0.0.1:" + FreePort() + "/";
            _listener.Prefixes.Add(Address);
            _listener.Start();

            Task.Run(async () =>
            {
                while (_listener.IsListening)
                {
                    HttpListenerContext context;
                    try
                    {
                        context = await _listener.GetContextAsync();
                    }
                    catch (Exception)
                    {
                        return; // The listener was stopped.
                    }

                    _ = Task.Run(() =>
                    {
                        try
                        {
                            handle(context);
                        }
                        catch (Exception)
                        {
                            // The client gave up first; that is what some of the checks are about.
                        }
                    });
                }
            });
        }

        public static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        public void Dispose() => _listener.Close();
    }
}
