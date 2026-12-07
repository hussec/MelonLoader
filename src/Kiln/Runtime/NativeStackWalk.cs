#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Kiln.Logging;
#if WINDOWS && X64
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Runtime;
#endif

namespace Kiln.Runtime;

/// <summary>One entry of a stack captured by <see cref="NativeStackWalk"/>.</summary>
public sealed class NativeFrame
{
    /// <summary>The return address found on the stack.</summary>
    public ulong Address { get; internal set; }

    /// <summary>Full path of the library or assembly the address lies in, when known.</summary>
    public string ModulePath { get; internal set; }

    /// <summary>Name of the function the address lies in, when known.</summary>
    public string Function { get; internal set; }

    /// <summary>Distance of the address from the start of <see cref="Function"/>.</summary>
    public ulong Offset { get; internal set; }

    /// <summary>True when the function is managed code compiled at run time.</summary>
    public bool IsManaged { get; internal set; }

    /// <summary>Set when the address lies at the start of a function Kiln has redirected: what the hook is.</summary>
    public string Hook { get; internal set; }

    public string ModuleName => ModulePath == null ? null : Path.GetFileName(ModulePath);

    public override string ToString()
    {
        var text = new StringBuilder("at ");

        // A symbol a long way before the address is the nearest export, not the function itself.
        if (Function != null && Offset < 0x4000)
        {
            if (IsManaged)
                text.Append("(managed) ");
            text.Append(Function);
            if (Offset != 0)
                text.Append(" + 0x").Append(Offset.ToString("X"));
        }
        else
        {
            text.Append("0x").Append(Address.ToString("X"));
        }

        text.Append(" in ").Append(ModuleName ?? "an unknown module");
        if (Hook != null)
            text.Append(" [hooked: ").Append(Hook).Append(']');
        return text.ToString();
    }
}

/// <summary>
/// Shows what is on the calling thread's stack below managed code: the game's and the engine's own
/// functions, which a managed stack trace leaves out. Meant for working out how the game got into a
/// hook.
///
/// Only the 64-bit Windows build can do this. The walk is a heuristic - it reads every value on the
/// stack and keeps those that point just past a call instruction - so expect the odd stale entry
/// left over from earlier calls. Names come from the system's symbol handler, which is told about
/// Microsoft's and Unity's public symbol servers and will download from them if it is able to.
/// </summary>
public static class NativeStackWalk
{
    private static readonly Logger Output = new Logger("NativeStack", Argb.Amber);
    private static readonly object Sync = new();
    private static readonly Dictionary<ulong, string> Hooks = new();

    // How far past a hooked address a return address may lie and still be put down to that function.
    private const ulong HookReach = 0x400;

    /// <summary>Whether <see cref="Capture"/> works in this build of Kiln.</summary>
    public static bool IsSupported =>
#if WINDOWS && X64
        true;
#else
        false;
#endif

    /// <summary>The calling thread's stack, innermost frame first.</summary>
    /// <exception cref="PlatformNotSupportedException">This is not the 64-bit Windows build.</exception>
    public static IReadOnlyList<NativeFrame> Capture()
    {
#if WINDOWS && X64
        lock (Sync)
            return Walk();
#else
        throw new PlatformNotSupportedException("Native stack capture is only available in the 64-bit Windows build of Kiln.");
#endif
    }

    /// <summary>The calling thread's stack as text, one frame to a line.</summary>
    public static string Describe()
    {
        var text = new StringBuilder();
        foreach (var frame in Capture())
            text.AppendLine(frame.ToString());
        return text.ToString();
    }

    /// <summary>Writes the calling thread's stack to the log.</summary>
    public static void WriteToLog()
    {
        foreach (var frame in Capture())
            Output.Info(frame.ToString());
    }

    /// <summary>Records that the function at <paramref name="target"/> has been redirected, so captures can say so.</summary>
    internal static void Track(IntPtr target, string description)
    {
        lock (Sync)
            Hooks[(ulong)target.ToInt64()] = description;
    }

    internal static void Forget(IntPtr target)
    {
        lock (Sync)
            Hooks.Remove((ulong)target.ToInt64());
    }

#if WINDOWS && X64
    private const uint MemCommit = 0x1000;
    private const uint PageGuard = 0x100;
    private const uint PageExecutableAndReadable = 0x20 | 0x40 | 0x80;

    private const uint UndecorateNames = 0x2;
    private const uint LoadSymbolsWhenNeeded = 0x4;
    private const int AlreadyInitialised = 87;

    // SYMBOL_INFOW, addressed by offset: the name is a variable-length tail a struct cannot express.
    private const int SymbolHeaderSize = 88;
    private const int SymbolNameLength = 76;
    private const int SymbolNameCapacity = 80;
    private const int SymbolName = 84;
    private const int LongestName = 512;

    private static bool _symbolsReady;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe List<NativeFrame> Walk()
    {
        GetCurrentThreadStackLimits(out var lowest, out var highest);

        // The stack grows downwards, so everything in use lies between a local of this method and the top.
        ulong marker = 0;
        var cursor = ((ulong)&marker + 7) & ~7UL;
        if (cursor < lowest || cursor >= highest)
            throw new InvalidOperationException("The stack is not where the system says it is.");

        var addresses = new List<ulong>();
        var region = default(MemoryRegion);
        for (; cursor + 8 <= highest; cursor += 8)
        {
            var value = *(ulong*)cursor;
            if (IsReturnAddress(value, ref region))
                addresses.Add(value);
        }

        var process = Process.GetCurrentProcess().Handle;
        PrepareSymbols(process);

        var frames = new List<NativeFrame>(addresses.Count);
        var symbol = stackalloc byte[SymbolHeaderSize + LongestName * sizeof(char)];
        var path = stackalloc char[1024];
        ManagedCode managed = null;
        try
        {
            foreach (var address in addresses)
            {
                var frame = new NativeFrame { Address = address, Hook = HookAt(address) };
                frames.Add(frame);

                var module = SymGetModuleBase64(process, address);
                if (module == 0)
                {
                    // In no library at all: most likely code the runtime compiled.
                    managed ??= new ManagedCode();
                    managed.Describe(frame);
                    continue;
                }

                var length = GetModuleFileNameW((IntPtr)(long)module, path, 1024);
                if (length > 0)
                    frame.ModulePath = new string(path, 0, (int)length);

                new Span<byte>(symbol, SymbolHeaderSize).Clear();
                *(uint*)symbol = SymbolHeaderSize;
                *(uint*)(symbol + SymbolNameCapacity) = LongestName;
                if (SymFromAddrW(process, address, out var offset, symbol))
                {
                    frame.Function = new string((char*)(symbol + SymbolName), 0, (int)*(uint*)(symbol + SymbolNameLength));
                    frame.Offset = offset;
                }
            }
        }
        finally
        {
            managed?.Dispose();
        }

        return frames;
    }

    private static string HookAt(ulong address)
    {
        foreach (var hook in Hooks)
        {
            if (address >= hook.Key && address - hook.Key < HookReach)
                return hook.Value;
        }
        return null;
    }

    private static void PrepareSymbols(IntPtr process)
    {
        if (_symbolsReady)
        {
            // Libraries loaded since the last capture are unknown to the handler until it is told to look.
            SymRefreshModuleList(process);
            return;
        }

        var cache = Path.Combine(Path.GetTempPath(), "Kiln_Symbols");
        Directory.CreateDirectory(cache);
        var search = "cache*" + cache
            + ";srv*https://msdl.microsoft.com/download/symbols"
            + ";srv*https://symbolserver.unity3d.com"
            + ";" + Paths.GameDirectory;

        SymSetOptions(UndecorateNames | LoadSymbolsWhenNeeded);
        if (!SymInitializeW(process, search, true))
        {
            // Someone else in the process may have set the handler up already, which suits us just as well.
            var error = Marshal.GetLastWin32Error();
            if (error != AlreadyInitialised)
                throw new InvalidOperationException("The symbol handler could not be started (error " + error + ").");
            SymRefreshModuleList(process);
        }

        _symbolsReady = true;
    }

    private struct MemoryRegion
    {
        public ulong Start;
        public ulong End;
        public bool Executable;
    }

    /// <summary>
    /// True when <paramref name="value"/> points into executable memory, immediately after something
    /// that decodes as a call instruction.
    /// </summary>
    private static unsafe bool IsReturnAddress(ulong value, ref MemoryRegion region)
    {
        const ulong longestCall = 7;
        if (value < 0x10000 + longestCall)
            return false;

        var first = value - longestCall;
        if (first < region.Start || value >= region.End)
        {
            if (VirtualQuery((IntPtr)(long)first, out var info, (UIntPtr)(uint)sizeof(MemoryInformation)) == UIntPtr.Zero)
                return false;

            region.Start = (ulong)info.BaseAddress.ToInt64();
            region.End = region.Start + (ulong)info.RegionSize;
            region.Executable = info.State == MemCommit
                && (info.Protect & PageExecutableAndReadable) != 0
                && (info.Protect & PageGuard) == 0;

            if (value >= region.End)
                return false;
        }

        return region.Executable && FollowsCall((byte*)value);
    }

    private static unsafe bool FollowsCall(byte* after)
    {
        // call rel32
        if (after[-5] == 0xE8)
            return true;

        // Every other form is FF /2, between two and seven bytes long depending on how the target
        // is addressed. Try each possible start and see whether the length it implies fits.
        for (var length = 2; length <= 7; length++)
        {
            if (after[-length] != 0xFF)
                continue;

            var modrm = after[-length + 1];
            if (((modrm >> 3) & 7) != 2)
                continue;

            var mode = modrm >> 6;
            var rm = modrm & 7;
            int implied;
            if (mode == 3)
                implied = 2;
            else if (mode == 1)
                implied = rm == 4 ? 4 : 3;
            else if (mode == 2)
                implied = rm == 4 ? 7 : 6;
            else if (rm == 5)
                implied = 6;
            else if (rm == 4)
                implied = length >= 3 && (after[-length + 2] & 7) == 5 ? 7 : 3;
            else
                implied = 2;

            if (implied == length)
                return true;
        }

        return false;
    }

    /// <summary>Names run-time compiled code, through a snapshot taken on first need and shared by the whole capture.</summary>
    private sealed class ManagedCode : IDisposable
    {
        private DataTarget _target;
        private ClrRuntime _runtime;
        private bool _unavailable;

        internal void Describe(NativeFrame frame)
        {
            if (_unavailable)
                return;

            try
            {
                if (_runtime == null)
                {
                    _target = DataTarget.CreateSnapshotAndAttach(Environment.ProcessId);
                    if (_target.ClrVersions.Length == 0)
                    {
                        _unavailable = true;
                        return;
                    }
                    _runtime = _target.ClrVersions[0].CreateRuntime();
                }

                var method = _runtime.GetMethodByInstructionPointer(frame.Address);
                if (method == null)
                    return;

                frame.IsManaged = true;
                frame.Function = method.Signature ?? method.Name;
                frame.ModulePath = method.Type?.Module?.Name;
                frame.Offset = frame.Address - method.NativeCode;
            }
            catch (Exception)
            {
                // Snapshots are not possible everywhere (Wine has no support for them). The frame
                // simply stays anonymous.
                _unavailable = true;
            }
        }

        public void Dispose()
        {
            _runtime?.Dispose();
            _target?.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryInformation
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public IntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32")]
    private static extern void GetCurrentThreadStackLimits(out ulong lowest, out ulong highest);

    [DllImport("kernel32")]
    private static extern UIntPtr VirtualQuery(IntPtr address, out MemoryInformation information, UIntPtr size);

    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern unsafe uint GetModuleFileNameW(IntPtr module, char* path, uint capacity);

    [DllImport("dbghelp")]
    private static extern uint SymSetOptions(uint options);

    [DllImport("dbghelp", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SymInitializeW(IntPtr process, string searchPath, [MarshalAs(UnmanagedType.Bool)] bool loadModules);

    [DllImport("dbghelp")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SymRefreshModuleList(IntPtr process);

    [DllImport("dbghelp")]
    private static extern ulong SymGetModuleBase64(IntPtr process, ulong address);

    [DllImport("dbghelp")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern unsafe bool SymFromAddrW(IntPtr process, ulong address, out ulong offset, byte* symbol);
#endif
}
#endif
