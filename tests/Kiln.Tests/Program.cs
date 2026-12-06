using System;
using System.IO;

namespace Kiln.Tests;

internal static class Program
{
    /// <summary>A throwaway folder standing in for a game directory.</summary>
    internal static string Sandbox { get; private set; }

    internal static string RepoRoot { get; private set; }

    private static int Main()
    {
        RepoRoot = FindRepoRoot();
        Sandbox = Path.Combine(Path.GetTempPath(), "kiln-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Sandbox);

        try
        {
            // The core normally learns its base directory from the bootstrap; here we play that part.
            var config = KilnConfig.FromHandoff(Sandbox + "\n");
            KilnConfig.Active = config;
            Paths.Initialise(config);

            ValueTests.Run();
            SignalTests.Run();
            ConfigTests.Run();
            LoadOrderTests.Run();
            SettingsTests.Run();
            ResolverTests.Run();
            AddonTests.Run();
        }
        catch (Exception failure)
        {
            Console.WriteLine();
            Console.WriteLine("The test run itself crashed:");
            Console.WriteLine(failure);
            return 2;
        }
        finally
        {
            try { Directory.Delete(Sandbox, true); } catch (IOException) { /* a watcher may still hold it; the OS cleans temp */ }
        }

        return Check.Summarise();
    }

    private static string FindRepoRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (folder != null && !File.Exists(Path.Combine(folder, "Directory.Build.props")))
            folder = Path.GetDirectoryName(folder);
        return folder ?? throw new InvalidOperationException("Run the tests from inside the repository.");
    }
}
