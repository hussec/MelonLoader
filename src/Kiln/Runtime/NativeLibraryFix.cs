#if NET6_0_OR_GREATER && OSX
using System.Reflection;
using System.Runtime.InteropServices;

namespace Kiln.Runtime;

/// <summary>
/// Helps Il2CppInterop find the game's code on macOS. It asks the runtime for a library called just
/// "GameAssembly", which works on Windows and Linux because the file sits beside the executable. In
/// an app bundle it lives under Contents/Frameworks, where nothing searches, so the bare name is
/// swapped for the full path Kiln has already worked out.
/// </summary>
internal static class NativeLibraryFix
{
    private const string BareName = "GameAssembly";

    internal static void Install()
    {
        Loader.Harmony.Patch(
            Lookup.Method(typeof(NativeLibrary), nameof(NativeLibrary.Load),
                typeof(string), typeof(Assembly), typeof(DllImportSearchPath?)),
            prefix: Lookup.Patch(typeof(NativeLibraryFix), nameof(UseFullPath)));
    }

    private static void UseFullPath(ref string __0)
    {
        if (__0 == BareName && Paths.GameAssemblyLibrary != null)
            __0 = Paths.GameAssemblyLibrary;
    }
}
#endif
