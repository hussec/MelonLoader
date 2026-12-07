using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace MelonLoader.NativeUtils;

/// <summary>Small helpers for finding one's way around native code in memory.</summary>
public static class CppUtils
{
    /// <summary>
    /// Walks backwards from <paramref name="ptr"/> to the nearest x86 frame prologue
    /// (<c>push ebp; mov ebp, esp</c>). Only meaningful for 32-bit code compiled with frame pointers.
    /// </summary>
    public static IntPtr FunctionStart(IntPtr ptr)
    {
        long address = ptr.ToInt64();
        while (!(Marshal.ReadByte((IntPtr)address) == 0x55
              && Marshal.ReadByte((IntPtr)(address + 1)) == 0x8B
              && Marshal.ReadByte((IntPtr)(address + 2)) == 0xEC))
            address--;
        return (IntPtr)address;
    }

    /// <summary>The destination of a relative CALL (E8) or JMP (E9) instruction, or zero for anything else.</summary>
    public static IntPtr ResolveRelativeInstruction(IntPtr instruction)
    {
        byte opcode = Marshal.ReadByte(instruction);
        if (opcode != 0xE8 && opcode != 0xE9)
            return IntPtr.Zero;

        long address = instruction.ToInt64();
        return ResolvePtrOffset((IntPtr)(address + 1), (IntPtr)(address + 5));
    }

    /// <summary>
    /// Applies the 32-bit displacement stored at <paramref name="offset32Ptr"/> to the address of the
    /// instruction that follows it. The sum wraps within the low 32 bits, as the processor's does.
    /// </summary>
    public static IntPtr ResolvePtrOffset(IntPtr offset32Ptr, IntPtr nextInstructionPtr)
    {
        uint displacement = unchecked((uint)Marshal.ReadInt32(offset32Ptr));
        long next = nextInstructionPtr.ToInt64();
        uint low = unchecked((uint)next);
        long high = next - low;
        return new IntPtr(high + unchecked(low + displacement));
    }

    /// <summary>
    /// Every place in a block of memory that matches a byte pattern such as "48 8B ?? ?? 05", where
    /// "??" stands for any byte.
    /// </summary>
    public static IntPtr[] SigscanAll(IntPtr module, int moduleSize, string signature)
    {
        ParsePattern(signature, out byte[] bytes, out bool[] wildcard);

        var found = new List<IntPtr>();
        if (bytes.Length == 0)
            return found.ToArray();

        long start = module.ToInt64();
        long last = start + moduleSize - bytes.Length;
        for (long address = start; address <= last; address++)
            if (Matches(address, bytes, wildcard))
                found.Add((IntPtr)address);

        return found.ToArray();
    }

    /// <summary>The first match of a byte pattern in a block of memory, or zero.</summary>
    public static IntPtr Sigscan(IntPtr module, int moduleSize, string signature)
    {
        ParsePattern(signature, out byte[] bytes, out bool[] wildcard);
        if (bytes.Length == 0)
            return IntPtr.Zero;

        long start = module.ToInt64();
        long last = start + moduleSize - bytes.Length;
        for (long address = start; address <= last; address++)
            if (Matches(address, bytes, wildcard))
                return (IntPtr)address;

        return IntPtr.Zero;
    }

    private static bool Matches(long address, byte[] bytes, bool[] wildcard)
    {
        for (int i = 0; i < bytes.Length; i++)
            if (!wildcard[i] && Marshal.ReadByte((IntPtr)(address + i)) != bytes[i])
                return false;
        return true;
    }

    private static void ParsePattern(string signature, out byte[] bytes, out bool[] wildcard)
    {
        string compact = (signature ?? "").Replace(" ", "");
        int count = compact.Length / 2;
        bytes = new byte[count];
        wildcard = new bool[count];

        for (int i = 0; i < count; i++)
        {
            if (compact[i * 2] == '?')
                wildcard[i] = true;
            else
                bytes[i] = byte.Parse(compact.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }
}
