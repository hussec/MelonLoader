using System;
using System.IO;
using System.Reflection;
using Kiln.Resolving;
using Mono.Cecil;

namespace Kiln.Tests;

internal static class ResolverTests
{
    internal static void Run()
    {
        Check.Section("Assembly resolution");

        var libs = Path.Combine(Program.Sandbox, "probe-libs");
        Directory.CreateDirectory(libs);
        WriteEmptyAssembly(libs, "ProbeTargetOne", new Version(1, 2, 3, 4));
        WriteEmptyAssembly(libs, "ProbeTargetTwo", new Version(1, 0, 0, 0));

        Check.That(!AssemblyProbe.IsAvailable("ProbeTargetOne"), "an assembly in an unregistered folder is unknown");
        AssemblyProbe.AddDirectory(libs);
        Check.That(AssemblyProbe.IsAvailable("ProbeTargetOne"), "registering the folder makes it available");
        Check.That(!AssemblyProbe.IsAvailable("NoSuchAssemblyAnywhere"), "names with no file stay unavailable");

        AssemblyProbe.Install();

        var first = AssemblyProbe.Resolve("ProbeTargetOne", new Version(9, 9, 9, 9));
        Check.That(first != null && first.GetName().Name == "ProbeTargetOne", "resolves from a search folder whatever version was asked for");
        Check.That(ReferenceEquals(first, AssemblyProbe.Resolve("ProbeTargetOne", new Version(1, 0, 0, 0))), "a second request, for another version, gets the copy already loaded");

        // The real path: the runtime fails to find something and asks us.
        var viaRuntime = Assembly.Load(new AssemblyName("ProbeTargetTwo"));
        Check.That(viaRuntime != null && viaRuntime.GetName().Name == "ProbeTargetTwo", "the runtime's own resolution falls through to the probe");

        Check.That(AssemblyProbe.Resolve("NoSuchAssemblyAnywhere", null) == null, "unknown names resolve to null rather than throwing");

        Func<string, Version, Assembly> custom = (name, _) => name == "ImaginaryAssembly" ? typeof(ResolverTests).Assembly : null;
        AssemblyProbe.AddResolver(custom);
        Check.That(ReferenceEquals(typeof(ResolverTests).Assembly, AssemblyProbe.Resolve("ImaginaryAssembly", null)), "custom resolvers are consulted");
        AssemblyProbe.RemoveResolver(custom);
        Check.That(AssemblyProbe.Resolve("ImaginaryAssembly", null) == null, "and can be removed");

        AssemblyProbe.RemoveDirectory(libs);
        Check.That(AssemblyProbe.IsAvailable("ProbeTargetOne"), "an assembly that is already loaded stays available after its folder is removed");
    }

    /// <summary>Writes a valid assembly containing nothing, which is all a resolver needs to find.</summary>
    internal static string WriteEmptyAssembly(string folder, string name, Version version)
    {
        var path = Path.Combine(folder, name + ".dll");
        using (var assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(name, version), name, ModuleKind.Dll))
            assembly.Write(path);
        return path;
    }
}
