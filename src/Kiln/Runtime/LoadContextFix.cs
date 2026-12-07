#if NET6_0_OR_GREATER
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using Kiln.Logging;

namespace Kiln.Runtime;

/// <summary>
/// Keeps everything in one load context. On modern .NET, <see cref="Assembly.Load(byte[])"/> and
/// <see cref="Assembly.LoadFile"/> each put the assembly in a private context of its own. Mods written
/// with Mono's single application domain in mind use both freely, and the result is the same library
/// loaded twice with types that refuse to convert to each other. Sending both calls to the default
/// context restores the behaviour that code expects.
///
/// The same place is where <see cref="AssemblyScreening"/> gets to look at whatever is about to be
/// loaded, from a file or from memory.
/// </summary>
internal static class LoadContextFix
{
    internal static void Install()
    {
        var harmony = Loader.Harmony;

        harmony.Patch(
            Lookup.Method(typeof(Assembly), nameof(Assembly.Load), typeof(byte[]), typeof(byte[])),
            prefix: Lookup.Patch(typeof(LoadContextFix), nameof(LoadBytesIntoDefault)));
        harmony.Patch(
            Lookup.Method(typeof(Assembly), nameof(Assembly.LoadFile), typeof(string)),
            prefix: Lookup.Patch(typeof(LoadContextFix), nameof(LoadFileIntoDefault)));

        // Screening an assembly loads the metadata reader, which is itself an assembly load; get all
        // of that out of the way before the loader's entry points start calling the screen.
        AssemblyScreening.WarmUp();

        // Loads from a file all end in one internal runtime call, whatever the route taken to it.
        var fromPath = typeof(AssemblyLoadContext).GetMethod("LoadFromPath", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMemberException("AssemblyLoadContext has no internal LoadFromPath.");
        harmony.Patch(fromPath, prefix: Lookup.Patch(typeof(LoadContextFix), nameof(ScreenPath)));

        // Loads from memory end in a sibling of it, but a patch on that one is never reached: on
        // .NET 6 the runtime's own code calls it without passing through the method's entry point.
        // The public method every such load goes through is patched in its place.
        harmony.Patch(
            Lookup.Method(typeof(AssemblyLoadContext), nameof(AssemblyLoadContext.LoadFromStream), typeof(Stream), typeof(Stream)),
            prefix: Lookup.Patch(typeof(LoadContextFix), nameof(ScreenStream)));
    }

    private static bool LoadBytesIntoDefault(byte[] __0, byte[] __1, ref Assembly __result)
    {
        // Let the runtime produce its usual exceptions for input it would reject anyway.
        if (__0 == null || __0.Length == 0)
            return true;

        using var image = new MemoryStream(__0, false);
        using var symbols = __1 == null ? null : new MemoryStream(__1, false);
        __result = AssemblyLoadContext.Default.LoadFromStream(image, symbols);
        return false;
    }

    private static bool LoadFileIntoDefault(string __0, ref Assembly __result)
    {
        if (string.IsNullOrEmpty(__0))
            return true;

        __result = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(__0));
        return false;
    }

    private static void ScreenPath(string ilPath)
    {
        if (ilPath != null)
            AssemblyScreening.Require(ilPath);
    }

    private static void ScreenStream(Stream __0)
    {
        // Streams that cannot be rewound are rejected by the runtime itself a moment later.
        if (__0 == null || !__0.CanSeek)
            return;

        var start = __0.Position;
        var remaining = __0.Length - start;
        if (remaining <= 0 || remaining > int.MaxValue)
            return;

        var image = new byte[remaining];
        var read = 0;
        while (read < image.Length)
        {
            var count = __0.Read(image, read, image.Length - read);
            if (count <= 0)
                break;
            read += count;
        }
        __0.Position = start;

        if (read == image.Length)
            AssemblyScreening.Require(image, "an assembly loaded from memory");
    }
}
#endif
