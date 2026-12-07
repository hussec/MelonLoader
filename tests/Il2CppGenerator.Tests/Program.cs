using System;
using System.Collections.Generic;
using System.IO;
using Kiln.Logging;

namespace Kiln.Il2CppGenerator.Tests;

internal static class Program
{
    /// <summary>A throwaway folder all fixtures live under.</summary>
    internal static string Sandbox { get; private set; }

    /// <summary>What the generator has logged, so checks can look at the wording users would see.</summary>
    internal static List<string> LogLines { get; } = new List<string>();

    private static int Main()
    {
        Sandbox = Path.Combine(Path.GetTempPath(), "kiln-generator-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Sandbox);
        Log.Written += entry =>
        {
            lock (LogLines)
                LogLines.Add(entry.Text ?? "");
        };

        try
        {
            ReleaseTests.Run();
            ConfigTests.Run();
            CacheTests.Run();
            OfflineTests.Run();
            DownloadTests.Run();
            RenameMapTests.Run();
            ArchiveTests.Run();
            DumperRunTests.Run();
            GenerationTests.Run();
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
            try { Directory.Delete(Sandbox, true); } catch (IOException) { /* the system clears its temp folder eventually */ }
        }

        return Check.Summarise();
    }
}
