using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;
using Kiln.Hosting;

namespace Kiln.Bootstrap.Runtime.CoreClr;

/// <summary>Starts CoreCLR inside the game process and hands control to Kiln's managed host.</summary>
internal static unsafe class CoreClrHost
{
    private const string DownloadPage = "https://dotnet.microsoft.com/download/dotnet/6.0";

    private static delegate* unmanaged<void> s_start;

    [ThreadStatic]
    private static List<string>? t_hostMessages;

    private enum Outcome
    {
        /// <summary>This installation cannot run the host; another one may.</summary>
        TryNext,
        /// <summary>A runtime was started in this process, so no other can be tried.</summary>
        Failed,
        Started,
    }

    /// <summary>
    /// Loads the managed host into a new CoreCLR instance.
    /// </summary>
    /// <returns>True when the host is ready and waiting for <see cref="Start"/>.</returns>
    public static bool Boot()
    {
        string folder = Path.Combine(KilnConfig.Active.BaseDirectory, Bridge.HomeFolder, Bridge.CoreClrFolder);
        string runtimeConfig = Path.Combine(folder, Bridge.HostAssembly + ".runtimeconfig.json");
        string hostAssembly = Path.Combine(folder, Bridge.HostAssembly + ".dll");

        foreach (string required in (ReadOnlySpan<string>)[runtimeConfig, hostAssembly])
        {
            if (File.Exists(required))
                continue;

            Log.Error($"'{required}' is missing. Kiln is not active; reinstall it to restore the file.");
            return false;
        }

        Outcome outcome = TryCandidates(runtimeConfig, hostAssembly, out bool anyCandidate);

#if WINDOWS
        if (outcome == Outcome.TryNext && DotnetInstaller.OfferInstall())
            outcome = TryCandidates(runtimeConfig, hostAssembly, out anyCandidate);
#endif

        if (outcome == Outcome.TryNext)
        {
            Log.Error(anyCandidate
                ? "None of the .NET installations found can run Kiln, which needs the .NET 6 runtime."
                : "No .NET runtime was found. Kiln needs the .NET 6 runtime to load mods into this game.");
            Log.Error($"Install the \".NET Runtime 6.0\" for this game's architecture from Microsoft: {DownloadPage}");
            Log.Error("If it is installed somewhere unusual, set loader.hostfxr_path in UserData/Kiln.cfg (or pass --kiln.hostfxr=<path>).");
        }

        return outcome == Outcome.Started;
    }

    /// <summary>Tells the managed host to begin. Does nothing when <see cref="Boot"/> did not succeed.</summary>
    public static void Start()
    {
        if (s_start != null)
            s_start();
    }

    private static Outcome TryCandidates(string runtimeConfig, string hostAssembly, out bool anyCandidate)
    {
        anyCandidate = false;

        foreach (DotnetCandidate candidate in DotnetLocator.Candidates())
        {
            anyCandidate = true;
            Log.Detail($"Trying the .NET host from {candidate.Origin}: '{candidate.HostFxrPath}'");

            Outcome outcome = TryCandidate(candidate, runtimeConfig, hostAssembly);
            if (outcome != Outcome.TryNext)
                return outcome;
        }

        return Outcome.TryNext;
    }

    private static Outcome TryCandidate(DotnetCandidate candidate, string runtimeConfig, string hostAssembly)
    {
        HostFxr? host = HostFxr.Load(candidate.HostFxrPath);
        if (host == null)
        {
            Log.Detail($"'{candidate.HostFxrPath}' could not be loaded as a .NET host.");
            return Outcome.TryNext;
        }

        // The host reports problems by printing them. Collected here, they can be put in the log
        // next to the error they explain - or dropped when the next installation works.
        List<string> messages = t_hostMessages = [];
        host.SetErrorWriter(&OnHostMessage);
        nint context = 0;

        try
        {
            int status = host.Initialise(runtimeConfig, candidate.DotnetRoot, out context);
            if (status < 0)
            {
                Log.Detail($"The .NET host from {candidate.Origin} cannot provide the runtime (0x{status:X8}).");
                foreach (string message in messages)
                    Log.Detail($"  {message}");
                return Outcome.TryNext;
            }

            nint boot = host.LoadEntryPoint(context, hostAssembly, Bridge.HostType, Bridge.HostBoot, out status);
            if (boot == 0)
            {
                Log.Error($"The .NET runtime from {candidate.Origin} started, but {Bridge.HostType}.{Bridge.HostBoot} could not be loaded from '{hostAssembly}' (0x{status:X8}).");
                foreach (string message in messages)
                    Log.Error($"  {message}");
                return Outcome.Failed;
            }

            Log.Info($".NET runtime: '{candidate.DotnetRoot ?? candidate.HostFxrPath}' (from {candidate.Origin})");
            if (candidate.DotnetRoot != null)
                AdvertiseRuntime(candidate.DotnetRoot);

            nint start = 0;
            int result = ((delegate* unmanaged<nint, nint*, int>)boot)(GameInfo.BootstrapHandle, &start);
            if (result != 0 || start == 0)
            {
                Log.Error($"The managed host did not start (code {result}). Its own messages above explain why.");
                return Outcome.Failed;
            }

            s_start = (delegate* unmanaged<void>)start;
            return Outcome.Started;
        }
        finally
        {
            host.Close(context);
            host.SetErrorWriter(null);
            t_hostMessages = null;
        }
    }

    /// <summary>
    /// Makes a runtime that is not installed machine-wide visible to anything the managed side
    /// launches, such as the tools that generate the game's interop assemblies.
    /// </summary>
    private static void AdvertiseRuntime(string dotnetRoot)
    {
        ProcessEnvironment.Set("DOTNET_ROOT", dotnetRoot);

        string searchPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        if (!searchPath.Split(Path.PathSeparator).Contains(dotnetRoot))
            ProcessEnvironment.Set("PATH", searchPath.Length == 0 ? dotnetRoot : dotnetRoot + Path.PathSeparator + searchPath);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnHostMessage(nint message)
    {
        // One message can be a whole paragraph; the log gets it a line at a time.
        string? text = HostText.Read(message);
        if (text == null || t_hostMessages == null)
            return;

        foreach (string line in text.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(line))
                t_hostMessages.Add(line.TrimEnd());
        }
    }
}
