using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Kiln.Native;

namespace Kiln.MelonCompat;

/// <summary>
/// The old pointer-to-pointer hooking convention (MelonUtils.NativeHookAttach), on Kiln's detours.
/// </summary>
/// <remarks>
/// The caller passes the address of a variable. Going in, the variable holds the function to hook;
/// coming out, it holds the trampoline. Detaching is given the same variable, which by then only
/// knows the trampoline, so the function each trampoline belongs to is remembered here.
/// </remarks>
internal static class LegacyHooks
{
    private static readonly Dictionary<IntPtr, IntPtr> FunctionByTrampoline = new Dictionary<IntPtr, IntPtr>();

    internal static void Attach(IntPtr variable, IntPtr detour)
    {
        if (variable == IntPtr.Zero)
            throw new ArgumentNullException(nameof(variable));

        IntPtr function = Marshal.ReadIntPtr(variable);
        IntPtr trampoline = NativeDetours.Attach(function, detour);

        lock (FunctionByTrampoline)
            FunctionByTrampoline[trampoline] = function;
        Marshal.WriteIntPtr(variable, trampoline);
    }

    internal static void Detach(IntPtr variable, IntPtr detour)
    {
        if (variable == IntPtr.Zero)
            throw new ArgumentNullException(nameof(variable));

        IntPtr trampoline = Marshal.ReadIntPtr(variable);
        IntPtr function;
        lock (FunctionByTrampoline)
        {
            // An address we never handed out is taken to be the function itself.
            if (!FunctionByTrampoline.TryGetValue(trampoline, out function))
                function = trampoline;
            FunctionByTrampoline.Remove(trampoline);
        }

        NativeDetours.Detach(function, detour);
        Marshal.WriteIntPtr(variable, function);
    }
}
