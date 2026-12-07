#if NET6_0_OR_GREATER
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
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
/// The same two choke points are where <see cref="AssemblyScreening"/> looks at whatever is about to
/// be loaded, by any route.
/// </summary>
internal static class LoadContextFix
{
    // Set once the runtime's own stream loader is being screened, so bytes handed to Assembly.Load
    // are not parsed a second time on their way through it.
    private static bool _streamsScreened;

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

        // These are the runtime's internal entry points; every managed route to a load ends in one.
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
        var fromPath = typeof(AssemblyLoadContext).GetMethod("LoadFromPath", hidden)
            ?? throw new MissingMemberException("AssemblyLoadContext has no internal LoadFromPath.");
        var fromStream = typeof(AssemblyLoadContext).GetMethod("LoadFromStream", hidden)
            ?? throw new MissingMemberException("AssemblyLoadContext has no internal LoadFromStream.");

        harmony.Patch(fromPath, prefix: Lookup.Patch(typeof(LoadContextFix), nameof(ScreenPath)));
        harmony.Patch(fromStream, prefix: Lookup.Patch(typeof(LoadContextFix), nameof(ScreenImage)));
        _streamsScreened = true;
    }

    private static bool LoadBytesIntoDefault(byte[] __0, byte[] __1, ref Assembly __result)
    {
        // Let the runtime produce its usual exceptions for input it would reject anyway.
        if (__0 == null || __0.Length == 0)
            return true;

        if (!_streamsScreened)
            AssemblyScreening.Require(__0, "an assembly loaded from memory");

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

    private static void ScreenImage(IntPtr ptrAssemblyArray, int iAssemblyArrayLen)
    {
        if (ptrAssemblyArray == IntPtr.Zero || iAssemblyArrayLen <= 0)
            return;

        var image = new byte[iAssemblyArrayLen];
        Marshal.Copy(ptrAssemblyArray, image, 0, iAssemblyArrayLen);
        AssemblyScreening.Require(image, "an assembly loaded from memory");
    }
}
#endif
