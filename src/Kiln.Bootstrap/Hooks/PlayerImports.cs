using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Hooks;

/// <summary>
/// Redirects functions the Unity player imports from other libraries by rewriting its import
/// table (plthook). Only calls made by the player itself are affected; the bootstrap and every
/// other library keep calling the real function.
/// </summary>
internal static unsafe partial class PlayerImports
{
    private const string Library = "plthook";
    private const string PlayerName = "UnityPlayer";

    [LibraryImport(Library, EntryPoint = "plthook_open")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int Open(nint* hook, byte* fileName);

    [LibraryImport(Library, EntryPoint = "plthook_open_by_handle")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int OpenByHandle(nint* hook, nint module);

    [LibraryImport(Library, EntryPoint = "plthook_replace", StringMarshalling = StringMarshalling.Utf8)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int Replace(nint hook, string function, nint replacement, nint* previous);

    [LibraryImport(Library, EntryPoint = "plthook_close")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial void Close(nint hook);

    [LibraryImport(Library, EntryPoint = "plthook_error")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial byte* LastError();

    private enum Target
    {
        Unknown,
        /// <summary>A separate UnityPlayer library, as every recent Unity version ships.</summary>
        PlayerLibrary,
        /// <summary>Older players are a single executable with the engine linked in.</summary>
        MainProgram,
        Unusable,
    }

    private static Target s_target;
    private static nint s_playerModule;

    /// <summary>
    /// Points each named import at its replacement. An import the player does not have is not an
    /// error: which C library functions it uses varies between Unity versions.
    /// </summary>
    /// <returns>The number of imports that were redirected.</returns>
    public static int Redirect(params ReadOnlySpan<(string Function, nint Replacement)> redirects)
    {
        nint hook = OpenTarget();
        if (hook == 0)
            return 0;

        int applied = 0;
        foreach ((string function, nint replacement) in redirects)
        {
            if (Replace(hook, function, replacement, null) == 0)
            {
                applied++;
                Log.Detail($"Redirected the player's import of {function}.");
            }
            else
            {
                Log.Detail($"The player's import of {function} was left alone: {NativeText.FromUtf8(LastError())}");
            }
        }

        Close(hook);
        return applied;
    }

    private static nint OpenTarget()
    {
        if (s_target == Target.Unknown)
            LocateTarget();

        nint hook = 0;
        int status = s_target switch
        {
            Target.PlayerLibrary => OpenByHandle(&hook, s_playerModule),
            Target.MainProgram => Open(&hook, null),
            _ => -1,
        };

        if (status == 0)
            return hook;

        if (s_target != Target.Unusable)
        {
            Log.Error($"The Unity player's import table could not be opened: {NativeText.FromUtf8(LastError())}");
            s_target = Target.Unusable;
        }

        return 0;
    }

    private static void LocateTarget()
    {
        string? path = FindLoadedPlayer();
        if (path != null)
            s_playerModule = OpenLoadedLibrary(path);

        if (s_playerModule != 0)
        {
            s_target = Target.PlayerLibrary;
            Log.Info($"Unity player: '{path}'");
        }
        else
        {
            s_target = Target.MainProgram;
            Log.Info($"No separate {PlayerName} library is loaded; treating the executable as the player.");
        }
    }

#if WINDOWS
    private static string? FindLoadedPlayer()
    {
        string name = PlayerName + ".dll";
        if (Win32.GetModuleHandle(name) != 0)
            return name;

        string beside = Path.Combine(GameInfo.GameDirectory, name);
        return File.Exists(beside) ? beside : null;
    }

    private static nint OpenLoadedLibrary(string path) => Win32.LoadLibrary(path);
#elif OSX
    private static string? FindLoadedPlayer()
    {
        // <Game>.app/Contents/Frameworks/UnityPlayer.dylib, next to Contents/MacOS.
        string contents = Path.GetDirectoryName(GameInfo.GameDirectory) ?? GameInfo.GameDirectory;
        string path = Path.Combine(contents, "Frameworks", PlayerName + ".dylib");
        return File.Exists(path) ? path : null;
    }

    private static nint OpenLoadedLibrary(string path) => Libc.DlOpen(path, Libc.RtldLazy | Libc.RtldNoLoad);
#else
    private static string? s_foundPlayer;

    private static string? FindLoadedPlayer()
    {
        s_foundPlayer = null;
        Libc.DlIteratePhdr(&InspectLoadedObject, 0);
        return s_foundPlayer;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int InspectLoadedObject(nint* info, nuint size, nint data)
    {
        // dl_phdr_info starts with the load address, then the path.
        string? path = NativeText.FromUtf8((byte*)info[1]);
        if (string.IsNullOrEmpty(path) || !Path.GetFileName(path).Contains(PlayerName, StringComparison.Ordinal))
            return 0;

        s_foundPlayer = path;
        return 1;
    }

    private static nint OpenLoadedLibrary(string path) => Libc.DlOpen(path, Libc.RtldLazy | Libc.RtldNoLoad);
#endif
}
