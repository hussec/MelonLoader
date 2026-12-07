#if !NET6_0_OR_GREATER && !WINDOWS
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace Kiln.Runtime;

/// <summary>
/// Teaches older Mono builds to read current terminfo files. ncurses 6.1 introduced a second file
/// format with 32-bit numbers (magic 0x21e); Mono's TermInfoReader of that era only knows the 16-bit
/// one (magic 0x11a) and throws on anything else, which takes System.Console down on any terminal
/// whose description uses the new format - xterm-256color on most current distributions.
/// </summary>
internal static class XTermFix
{
    private const short LegacyMagic = 0x11a;
    private const short ExtendedMagic = 0x21e;

    // Width in bytes of each entry in the numbers section of the file being read. Public and static
    // because the patched Mono methods load it directly.
    public static int NumberWidth = 2;

    internal static void Install()
    {
        // Mono without a ConsoleDriver is too old to read terminfo at all.
        if (typeof(Console).Assembly.GetType("System.ConsoleDriver") == null)
            return;

        // Mono that already distinguishes the two formats has the fix built in.
        if (AccessTools.Method("System.TermInfoReader:DetermineVersion") != null)
            return;

        var reader = Lookup.Type(typeof(Console).Assembly, "System.TermInfoReader");
        var numbers = new[] { Lookup.Type(typeof(Console).Assembly, "System.TermInfoNumbers") };
        var strings = new[] { Lookup.Type(typeof(Console).Assembly, "System.TermInfoStrings") };
        var harmony = Loader.Harmony;

        harmony.Patch(Lookup.Method(reader, "ReadHeader"),
            prefix: Lookup.Patch(typeof(XTermFix), nameof(ReadHeader)));
        harmony.Patch(Lookup.Method(reader, "Get", numbers),
            transpiler: Lookup.Patch(typeof(XTermFix), nameof(PatchNumberLookup)));
        harmony.Patch(Lookup.Method(reader, "Get", strings),
            transpiler: Lookup.Patch(typeof(XTermFix), nameof(PatchStringLookup)));
        harmony.Patch(Lookup.Method(reader, "GetStringBytes", strings),
            transpiler: Lookup.Patch(typeof(XTermFix), nameof(PatchStringLookup)));
    }

    /// <summary>Reads one entry of the numbers section at whichever width the current file uses.</summary>
    public static int ReadNumber(byte[] buffer, int offset)
        => NumberWidth == 2 ? ReadInt16(buffer, offset) : ReadInt32(buffer, offset);

    /// <summary>
    /// Stands in for TermInfoReader.ReadHeader: the same six 16-bit fields, except that either magic
    /// number is accepted and remembered.
    /// </summary>
    private static bool ReadHeader(byte[] buffer, ref int position,
        ref short ___boolSize, ref short ___numSize, ref short ___strOffsets)
    {
        var magic = ReadInt16(buffer, position);
        switch (magic)
        {
            case LegacyMagic:
                NumberWidth = 2;
                break;
            case ExtendedMagic:
                NumberWidth = 4;
                break;
            default:
                throw new Exception("Unrecognised terminfo format (magic 0x" + magic.ToString("x") + ").");
        }

        // magic, then the length of the names section, which nothing here needs.
        position += 4;
        ___boolSize = ReadInt16(buffer, position);
        position += 2;
        ___numSize = ReadInt16(buffer, position);
        position += 2;
        ___strOffsets = ReadInt16(buffer, position);
        // the string offsets count, then the size of the string table, also unused.
        position += 4;

        return false;
    }

    // The two transpilers below edit by position. The method bodies involved were identical in every
    // Mono release that still needs this fix, and matching on their shape would be no sturdier.

    /// <summary>In Get(TermInfoNumbers): index by the real entry width and read with <see cref="ReadNumber"/>.</summary>
    private static IEnumerable<CodeInstruction> PatchNumberLookup(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        if (code.Count <= 39)
            throw new InvalidOperationException("TermInfoReader.Get(TermInfoNumbers) is not the method this fix was written for.");

        code[31] = new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(XTermFix), nameof(NumberWidth)));
        code[36] = new CodeInstruction(OpCodes.Nop);
        code[39] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(XTermFix), nameof(ReadNumber)));
        return code;
    }

    /// <summary>In the string lookups: skip the numbers section using its real entry width.</summary>
    private static IEnumerable<CodeInstruction> PatchStringLookup(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        if (code.Count <= 32)
            throw new InvalidOperationException("A TermInfoReader string lookup is not the method this fix was written for.");

        code[32] = new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(XTermFix), nameof(NumberWidth)));
        return code;
    }

    private static short ReadInt16(byte[] buffer, int offset)
        => (short)(buffer[offset] | (buffer[offset + 1] << 8));

    private static int ReadInt32(byte[] buffer, int offset)
        => buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);
}
#endif
