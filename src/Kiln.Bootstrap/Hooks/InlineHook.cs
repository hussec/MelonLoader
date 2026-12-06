using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;

namespace Kiln.Bootstrap.Hooks;

/// <summary>
/// Inline function hooks (Dobby), offered to the managed core through the bridge exports.
/// The calling pattern follows the familiar detour convention: a pointer variable holds the
/// function to hook going in and the way to call the original coming out.
/// </summary>
internal static unsafe partial class InlineHook
{
    private const string Library = "dobby";

    [LibraryImport(Library, EntryPoint = "DobbyHook")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int DobbyHook(nint address, nint replacement, nint* original);

    [LibraryImport(Library, EntryPoint = "DobbyDestroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int DobbyDestroy(nint address);

    private static readonly Lock Gate = new();

    /// <summary>Trampoline handed to the caller, mapped to the function it stands for.</summary>
    private static readonly Dictionary<nint, nint> Hooked = [];

    /// <summary>
    /// Hooks the function <paramref name="slot"/> points at. On success the slot receives the
    /// trampoline that calls the original; on failure it is left unchanged.
    /// </summary>
    public static void Attach(nint* slot, nint detour)
    {
        if (slot == null || *slot == 0 || detour == 0)
            return;

        nint function = *slot;
        nint trampoline = 0;

        lock (Gate)
        {
            if (DobbyHook(function, detour, &trampoline) != 0 || trampoline == 0)
            {
                Log.Error($"The function at 0x{function:X} could not be hooked.");
                return;
            }

            Hooked[trampoline] = function;
        }

        *slot = trampoline;
    }

    /// <summary>
    /// Removes a hook. The slot may hold either the trampoline <see cref="Attach"/> returned or
    /// the address of the hooked function; afterwards it holds the function itself again.
    /// </summary>
    public static void Detach(nint* slot)
    {
        if (slot == null || *slot == 0)
            return;

        nint function;
        lock (Gate)
        {
            if (!Hooked.Remove(*slot, out function))
            {
                function = *slot;
                foreach ((nint trampoline, nint original) in Hooked)
                {
                    if (original != function)
                        continue;
                    Hooked.Remove(trampoline);
                    break;
                }
            }

            // Dobby answers -1 for an address it holds no hook for, which leaves nothing to undo.
            if (DobbyDestroy(function) is not (0 or -1))
                Log.Error($"The hook on the function at 0x{function:X} could not be removed.");
        }

        *slot = function;
    }
}
