using System;
using Kiln.Logging;

namespace Kiln.Runtime;

/// <summary>
/// Workarounds for defects in the runtimes and libraries Kiln sits on. Each lives in its own file under
/// Runtime/; this class only decides which apply to the current build and the order they go in.
/// </summary>
internal static partial class RuntimePatches
{
    /// <summary>Applied before Harmony is first used.</summary>
    internal static void BeforeHarmony()
    {
#if !NET6_0_OR_GREATER
        Apply("TLS and certificate handling", ServerCertificateFix.Install);
#if !WINDOWS
        // Has to precede Harmony: creating the first patch is what makes MonoMod choose its backend.
        Apply("native detour backend", MonoDetourBackend.Select);
#endif
#endif
    }

    /// <summary>Applied once Kiln's own Harmony instance exists.</summary>
    internal static void AfterHarmony()
    {
        // The two fixes other start-up code is most likely to trip over go first.
#if !NET6_0_OR_GREATER && !WINDOWS
        Apply("terminal description parsing", XTermFix.Install);
#endif
#if OSX
        Apply("process module listing", ProcessModulesFix.Install);
#endif

        Apply("detour context disposal", DetourContextDisposeFix.Install);

#if NET6_0_OR_GREATER
        Apply("assembly load contexts", LoadContextFix.Install);
        Apply("assembly redirects", AssemblyRedirects.Install);
#endif

        Apply("invariant culture", InvariantCulture.Install);
        Apply("static patch methods", InstancePatchGuard.Install);

#if WINDOWS
        Apply("process main window lookup", ProcessWindowFix.Install);
#endif

#if NET6_0_OR_GREATER
#if OSX
        Apply("game library lookup", NativeLibraryFix.Install);
#endif
        // Mods cannot work without these, so their failures are reported as errors rather than warnings.
        Apply("class injection", InteropClassInjectorFixes.Install, essential: true);
        Apply("interop generator contexts", InteropGeneratorFixes.Install, essential: true);
        Apply("injector hook selection", InteropInjectorSetupFix.Install, essential: true);
        Apply("internal call injection", ICallInjector.Install, essential: true);

        // Not a patch, but it has the same deadline: it must be listening before the first plugin loads.
        Interop.Il2CppRuntime.Prepare();
#endif

#if WINDOWS
        Apply("console close handling", ConsoleCloseHandler.Install);
#endif
    }

    /// <summary>Undoes anything that must not outlive the loader.</summary>
    internal static void Shutdown()
    {
#if NET6_0_OR_GREATER
        ICallInjector.Shutdown();
        InteropGeneratorFixes.Shutdown();
#endif
    }

    /// <summary>
    /// Runs one fix in isolation. A workaround that cannot be applied is worth telling the user about,
    /// but it must never stop the others, or the loader itself, from starting.
    /// </summary>
    private static void Apply(string what, Action install, bool essential = false)
    {
        try
        {
            install();
            Log.Core.Debug("Runtime fix ready: " + what);
        }
        catch (Exception failure)
        {
            var message = "The runtime fix for " + what + " could not be applied:";
            if (essential)
                Log.Core.Error(message, failure);
            else
                Log.Core.Warn(message + Environment.NewLine + failure);
        }
    }
}
