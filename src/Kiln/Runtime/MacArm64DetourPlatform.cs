#if !NET6_0_OR_GREATER && OSX && ARM64
using System;
using System.Runtime.InteropServices;
using Kiln.Hosting;
using MonoMod.RuntimeDetour;

namespace Kiln.Runtime;

/// <summary>
/// Lets MonoMod patch JIT-compiled code on Apple silicon. There, memory holding JIT output is
/// writable or executable per thread, never both, and it cannot be re-protected the usual way - so
/// MonoMod's "make writable, write the jump, make executable" sequence faults on the first write.
/// The only supported route is to flip the calling thread's JIT write protection around the copy,
/// and that has to happen in ahead-of-time compiled code: managed code cannot run while its own
/// pages are switched to writable. The bootstrap provides that routine; this platform sends every
/// write through it and leaves everything else to the platform it wraps.
/// </summary>
internal sealed class MacArm64DetourPlatform : IDetourNativePlatform
{
    /// <summary>
    /// Optional bootstrap export: <c>int kiln_jit_copy(void* destination, const void* source, size_t length)</c>.
    /// Returns non-zero on success. Called with a zero length it only reports whether the system
    /// supports per-thread JIT write protection.
    /// </summary>
    private const string JitCopyExport = "kiln_jit_copy";

    // MonoMod's ARM platform numbers its detour shapes; on 64-bit it only ever produces this one:
    // a literal load, an indirect branch and the 8-byte target address.
    private const byte AArch64Detour = 4;
    private const uint AArch64DetourSize = 16;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int JitCopyFn(IntPtr destination, IntPtr source, UIntPtr length);

    private readonly IDetourNativePlatform _inner;
    private readonly JitCopyFn _jitCopy;

    public MacArm64DetourPlatform(IDetourNativePlatform inner)
    {
        _inner = inner;

        // Without the export, or on hardware without the protection, this class is a plain pass-through.
        if (NativeBridge.Bootstrap != null
            && NativeBridge.Bootstrap.TryGetFunction<JitCopyFn>(JitCopyExport, out var copy)
            && copy(IntPtr.Zero, IntPtr.Zero, UIntPtr.Zero) != 0)
            _jitCopy = copy;
    }

    public NativeDetourData Create(IntPtr from, IntPtr to, byte? type = null) => _inner.Create(from, to, type);

    public void Free(NativeDetourData detour) => _inner.Free(detour);

    public void Apply(NativeDetourData detour)
    {
        if (_jitCopy == null || detour.Size == 0 || detour.Extra != IntPtr.Zero)
        {
            _inner.Apply(detour);
            return;
        }

        // Let the wrapped platform assemble the jump in ordinary memory, then move it into place
        // through the bootstrap.
        var scratch = Marshal.AllocHGlobal((int)detour.Size);
        try
        {
            var staged = detour;
            staged.Method = scratch;
            _inner.Apply(staged);

            if (!Write(detour.Method, scratch, detour.Size))
                _inner.Apply(detour);
        }
        finally
        {
            Marshal.FreeHGlobal(scratch);
        }
    }

    public void Copy(IntPtr src, IntPtr dst, byte type)
    {
        // Restoring a method's original bytes writes to JIT memory just as applying a detour does.
        if (_jitCopy != null && type == AArch64Detour && Write(dst, src, AArch64DetourSize))
            return;

        _inner.Copy(src, dst, type);
    }

    // With the bootstrap doing the writes there is no protection to change, and trying to change it
    // is exactly what the system refuses.

    public void MakeWritable(IntPtr src, uint size)
    {
        if (_jitCopy == null)
            _inner.MakeWritable(src, size);
    }

    public void MakeExecutable(IntPtr src, uint size)
    {
        if (_jitCopy == null)
            _inner.MakeExecutable(src, size);
        else
            sys_icache_invalidate(src, (UIntPtr)size);
    }

    public void MakeReadWriteExecutable(IntPtr src, uint size)
    {
        if (_jitCopy == null)
            _inner.MakeReadWriteExecutable(src, size);
        else
            sys_icache_invalidate(src, (UIntPtr)size);
    }

    /// <summary>Uses the system call: the wrapped platform flushes by running a hand-assembled stub, which needs writable-and-executable memory.</summary>
    public void FlushICache(IntPtr src, uint size) => sys_icache_invalidate(src, (UIntPtr)size);

    public IntPtr MemAlloc(uint size) => _inner.MemAlloc(size);

    public void MemFree(IntPtr ptr) => _inner.MemFree(ptr);

    private bool Write(IntPtr destination, IntPtr source, uint length)
        => _jitCopy(destination, source, (UIntPtr)length) != 0;

    [DllImport("libSystem.B.dylib")]
    private static extern void sys_icache_invalidate(IntPtr start, UIntPtr length);
}
#endif
