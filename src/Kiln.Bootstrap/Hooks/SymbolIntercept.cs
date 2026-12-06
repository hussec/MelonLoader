using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;
using Kiln.Bootstrap.Runtime.Il2Cpp;
using Kiln.Bootstrap.Runtime.Mono;

namespace Kiln.Bootstrap.Hooks;

/// <summary>
/// The player finds its scripting runtime's functions by name at run time. By answering those
/// look-ups ourselves, a few chosen entry points can be swapped for Kiln's own without touching
/// the runtime's code: the player simply calls what it was given.
/// </summary>
internal static unsafe class SymbolIntercept
{
    private enum Runtime
    {
        Undecided,
        Mono,
        Il2Cpp,
        /// <summary>The runtime lacked something Kiln needs; the game is left to run unmodified.</summary>
        Abandoned,
    }

    private static readonly Lock Gate = new();
    private static Runtime s_runtime;

    public static void Install()
    {
#if OSX
        // The import table of the player cannot be rewritten on current macOS (its binaries use
        // chained fix-ups), so dlsym is interposed by the C++ shim, which calls back into here.
        MacShim.RegisterDlsymCallback(&OnInterposedLookup);
        Log.Detail("Registered for the player's symbol look-ups.");
#elif WINDOWS
        if (PlayerImports.Redirect(("GetProcAddress", (nint)(delegate* unmanaged[Stdcall]<nint, byte*, nint>)&OnGetProcAddress)) == 0)
            Log.Error("The player does not import GetProcAddress, so its runtime cannot be intercepted. Kiln will not load.");
#else
        if (PlayerImports.Redirect(("dlsym", (nint)(delegate* unmanaged[Cdecl]<nint, byte*, nint>)&OnDlsym)) == 0)
            Log.Error("The player does not import dlsym, so its runtime cannot be intercepted. Kiln will not load.");
#endif
    }

#if OSX
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnInterposedLookup(nint module, byte* symbol, nint real) => Answer(module, symbol, real);
#elif WINDOWS
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnGetProcAddress(nint module, byte* symbol)
    {
        nint real = Win32.GetProcAddress(module, symbol);

        // A "name" below 64K is an ordinal, not a pointer to text.
        return (nuint)symbol <= ushort.MaxValue ? real : Answer(module, symbol, real);
    }
#else
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnDlsym(nint module, byte* symbol) => Answer(module, symbol, Libc.DlSym(module, symbol));
#endif

    /// <summary>Decides what the player receives for a look-up whose real answer is <paramref name="real"/>.</summary>
    private static nint Answer(nint module, byte* symbol, nint real)
    {
        if (real == 0 || symbol == null || s_runtime == Runtime.Abandoned)
            return real;

        // The player resolves hundreds of symbols; all but a handful are dismissed here without allocating.
        ReadOnlySpan<byte> name = NativeText.SpanOf(symbol);
        bool mono = name.StartsWith("mono_"u8);
        if (!mono && !name.StartsWith("il2cpp_"u8))
            return real;

        try
        {
            string text = NativeText.Decode(name);
            nint detour = mono ? MonoHost.DetourFor(text) : Il2CppHost.DetourFor(text);
            if (detour == 0 || !EnsureBound(mono ? Runtime.Mono : Runtime.Il2Cpp, module))
                return real;

            Log.Detail($"Answering the look-up of {text} with Kiln's own entry point.");
            return detour;
        }
        catch (Exception problem)
        {
            Log.Error($"Symbol interception failed and has been switched off: {problem}");
            s_runtime = Runtime.Abandoned;
            return real;
        }
    }

    /// <summary>
    /// The first intercepted look-up reveals which runtime the game uses and which module it lives in.
    /// </summary>
    private static bool EnsureBound(Runtime runtime, nint module)
    {
        lock (Gate)
        {
            if (s_runtime == runtime)
                return true;
            if (s_runtime != Runtime.Undecided)
                return false;

            Log.Detail($"The game runs on {runtime}; binding to its runtime library.");
            bool bound = runtime == Runtime.Mono ? MonoHost.Bind(module) : Il2CppHost.Bind(module);
            s_runtime = bound ? runtime : Runtime.Abandoned;

            // From here on the runtime and the managed code inside it need working standard streams.
            StandardStreams.RevealToRuntime();
            return bound;
        }
    }
}
