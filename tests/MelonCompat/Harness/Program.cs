using System;
using System.IO;
#if NET6_0_OR_GREATER
using System.Runtime.Loader;
#endif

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
        var kilnRuntime = arguments.Length > 0 ? arguments[0] : BuildPaths.KilnRuntimeDir;
        Samples = arguments.Length > 1 ? arguments[1] : BuildPaths.SampleMelonsDir;

        _report = System.Console.Out;
        Console = new Tee(System.Console.Out);
        System.Console.SetOut(Console);

        Sandbox = Path.Combine(Path.GetTempPath(), "kiln-meloncompat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Sandbox);
        try
        {
            // An installed copy of Kiln, compatibility layer included, as a user's game folder has it.
            var installed = Path.Combine(Path.Combine(Sandbox, "Kiln"), Path.GetFileName(kilnRuntime.TrimEnd('/', '\\')));
            CopyFolder(kilnRuntime, installed);
            Report("Runtime:     " + RuntimeName());
            Report("Game folder: " + Sandbox);
            Report("Kiln from:   " + kilnRuntime);

            // The native host normally makes Kiln's folder the place assemblies are found.
#if NET6_0_OR_GREATER
            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                var candidate = Path.Combine(installed, name.Name + ".dll");
                return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
            };
#else
            AppDomain.CurrentDomain.AssemblyResolve += (sender, request) =>
            {
                var candidate = Path.Combine(installed, new System.Reflection.AssemblyName(request.Name).Name + ".dll");
                return File.Exists(candidate) ? System.Reflection.Assembly.LoadFrom(candidate) : null;
            };
#endif

            // By name, so that no runtime tries to load the scenario (and with it Kiln) while it is
            // still preparing this method.
            try
            {
                Type.GetType("MelonCompat.Harness.Scenario", true)
                    .GetMethod("Run", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null, null);
            }
            catch (System.Reflection.TargetInvocationException wrapped)
            {
                throw wrapped.InnerException ?? wrapped;
            }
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

    private static string RuntimeName()
    {
        var mono = Type.GetType("Mono.Runtime");
        if (mono == null)
            return ".NET " + Environment.Version;

        var describe = mono.GetMethod("GetDisplayName", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        return "Mono " + (describe == null ? Environment.Version.ToString() : describe.Invoke(null, null));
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
