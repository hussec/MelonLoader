namespace Kiln.Runtime;

/// <summary>
/// Workarounds for defects in the runtimes and libraries Kiln sits on. Each lives in its own file under
/// Runtime/; this class only decides the order they are applied in.
/// </summary>
internal static partial class RuntimePatches
{
    /// <summary>Applied before Harmony is first used.</summary>
    internal static void BeforeHarmony()
    {
#if !NET6_0_OR_GREATER && !WINDOWS
        // MonoMod normally works out the CPU by launching `uname`, which on Unity's Mono initialises
        // System.Console too early and breaks terminal handling. Tell it the answer instead.
        MonoMod.RuntimeDetour.DetourHelper.Native =
            new MonoMod.RuntimeDetour.Platforms.DetourNativeMonoPosixPlatform(
#if ARM64
                new MonoMod.RuntimeDetour.Platforms.DetourNativeARMPlatform());
#else
                new MonoMod.RuntimeDetour.Platforms.DetourNativeX86Platform());
#endif
#endif
    }

    /// <summary>Applied once Kiln's own Harmony instance exists.</summary>
    internal static void AfterHarmony()
    {
    }

    /// <summary>Undoes anything that must not outlive the loader.</summary>
    internal static void Shutdown()
    {
    }
}
