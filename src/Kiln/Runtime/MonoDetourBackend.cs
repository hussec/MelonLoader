#if !NET6_0_OR_GREATER && !WINDOWS
using MonoMod.RuntimeDetour;
using MonoMod.RuntimeDetour.Platforms;

namespace Kiln.Runtime;

/// <summary>
/// Chooses MonoMod's native detour backend by hand. Left to itself MonoMod works out the CPU by
/// launching <c>uname</c>, and on Unity's Mono starting a process runs System.Console's static
/// constructor - before <see cref="XTermFix"/> has had a chance to repair the terminal reader it uses.
/// The build already knows which CPU it is for, so the question never needs asking.
/// </summary>
internal static class MonoDetourBackend
{
    internal static void Select()
    {
#if OSX && ARM64
        DetourHelper.Native = new MacArm64DetourPlatform(new DetourNativeARMPlatform());
#else
        DetourHelper.Native = new DetourNativeMonoPosixPlatform(new DetourNativeX86Platform());
#endif
    }
}
#endif
