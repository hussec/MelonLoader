using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace MelonCompat.Harness;

/// <summary>
/// Loads mods that were compiled against the real MelonLoader through Kiln and its compatibility
/// layer, with no game present, and checks that they behave as their authors would expect.
/// </summary>
/// <remarks>
/// The harness builds a throwaway game folder with Kiln installed in it, then plays the two parts that
/// are missing without a game: the native bootstrap (which tells Kiln where it is) and the engine
/// (which produces frames, scenes and coroutine steps). Everything in between is the real thing: the
/// real Kiln.dll, the real layer picked up from Kiln's Extensions folder, the real addon loader.
/// </remarks>
internal static class Program
{
    // Nothing in this class may mention a Kiln type: Kiln.dll only becomes loadable once Main has
    // said where it is. Everything that uses Kiln is in Scenario.

    internal static string Sandbox { get; private set; }
    internal static string Samples { get; private set; }
    internal static Tee Console { get; private set; }

    private static TextWriter _report;

    /// <summary>Harness output goes round the capture, so that checks on console text only see Kiln's.</summary>
    internal static void Report(string line) => _report.WriteLine(line);

    private static int Main(string[] arguments)
    {
        var kilnRuntime = arguments.Length > 0 ? arguments[0] : Metadata("KilnRuntimeDir");
        Samples = arguments.Length > 1 ? arguments[1] : Metadata("SampleMelonsDir");

        _report = System.Console.Out;
        Console = new Tee(System.Console.Out);
        System.Console.SetOut(Console);

        Sandbox = Path.Combine(Path.GetTempPath(), "kiln-meloncompat-" + Guid.NewGuid().ToString("N"));
        try
        {
            // An installed copy of Kiln, compatibility layer included, as a user's game folder has it.
            var installed = Path.Combine(Sandbox, "Kiln", "net6");
            CopyFolder(kilnRuntime, installed);
            Report("Game folder: " + Sandbox);
            Report("Kiln from:   " + kilnRuntime);

            // The native host normally makes Kiln's folder the place assemblies are found.
            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                var candidate = Path.Combine(installed, name.Name + ".dll");
                return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
            };

            Scenario.Run();
        }
        catch (Exception failure)
        {
            Report("");
            Report("The test run itself crashed:");
            Report(failure.ToString());
            return 2;
        }
        finally
        {
            try { Directory.Delete(Sandbox, true); } catch (IOException) { /* the OS cleans temp */ }
        }

        return Check.Summarise();
    }

    private static string Metadata(string key)
    {
        foreach (var attribute in typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            if (attribute.Key == key)
                return attribute.Value;
        throw new InvalidOperationException("The harness was built without " + key + ".");
    }

    private static void CopyFolder(string from, string to)
    {
        if (!Directory.Exists(from))
            throw new DirectoryNotFoundException("No built Kiln at " + from + ". Build Kiln and the compatibility layer first.");

        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        foreach (var child in Directory.GetDirectories(from))
            CopyFolder(child, Path.Combine(to, Path.GetFileName(child)));
    }
}
