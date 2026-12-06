#if WINDOWS
using System.Diagnostics;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Runtime.CoreClr;

/// <summary>
/// Windows only: offers to fetch and run Microsoft's own installer for the .NET 6 runtime when
/// none can be found. Nothing is downloaded unless the user agrees.
/// </summary>
internal static class DotnetInstaller
{
    // Microsoft's permanent redirect to the latest .NET 6 runtime installer.
#if X64
    private const string InstallerUrl = "https://aka.ms/dotnet/6.0/dotnet-runtime-win-x64.exe";
#elif ARM64
    private const string InstallerUrl = "https://aka.ms/dotnet/6.0/dotnet-runtime-win-arm64.exe";
#else
    private const string InstallerUrl = "https://aka.ms/dotnet/6.0/dotnet-runtime-win-x86.exe";
#endif

    private static bool s_offered;

    /// <returns>True when the installer ran to completion, so another search is worthwhile.</returns>
    public static bool OfferInstall()
    {
        if (s_offered)
            return false;
        s_offered = true;

        int answer = Win32.MessageBox(0,
            "Kiln needs the Microsoft .NET 6 runtime to load mods into this game, and it is not installed.\n\n" +
            "Download it from Microsoft and install it now?\n\n" +
            "Choose No to start the game without mods.",
            "Kiln",
            Win32.MbYesNo | Win32.MbIconQuestion | Win32.MbSetForeground | Win32.MbTopMost);
        if (answer != Win32.IdYes)
        {
            Log.Info("The offer to install the .NET runtime was declined.");
            return false;
        }

        string installer = Path.Combine(Path.GetTempPath(), $"kiln-dotnet-runtime-{Environment.ProcessId}.exe");
        try
        {
            Log.Info($"Downloading the .NET runtime installer from {InstallerUrl}");
            Download(installer);

            Log.Info("Running the .NET runtime installer...");
            using Process? process = Process.Start(new ProcessStartInfo(installer, "/install /passive /norestart") { UseShellExecute = false });
            if (process == null)
            {
                Log.Error("The .NET runtime installer could not be started.");
                return false;
            }

            process.WaitForExit();
            if (process.ExitCode != 0)
                Log.Warning($"The .NET runtime installer finished with code {process.ExitCode}.");
            return true;
        }
        catch (Exception problem)
        {
            Log.Error($"The .NET runtime could not be installed automatically: {problem.Message}");
            return false;
        }
        finally
        {
            try
            {
                File.Delete(installer);
            }
            catch
            {
                // A stray file in the temporary folder is not worth reporting.
            }
        }
    }

    private static void Download(string destination)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Kiln");

        using HttpResponseMessage response = client.GetAsync(InstallerUrl, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();

        using Stream source = response.Content.ReadAsStream();
        using var file = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        source.CopyTo(file);
    }
}
#endif
