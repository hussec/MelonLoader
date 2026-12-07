using System;
using System.Runtime.InteropServices;
using Kiln.Logging;

namespace MelonLoader.Logging;

/// <summary>
/// The colour type of the MelonLoader logging API: a packed 0xAARRGGBB value.
/// It converts losslessly to and from Kiln's <see cref="Argb"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly partial struct ColorARGB : IEquatable<ColorARGB>
{
    private readonly uint _packed;

    private ColorARGB(uint packed) => _packed = packed;

    public byte A => (byte)(_packed >> 24);
    public byte R => (byte)(_packed >> 16);
    public byte G => (byte)(_packed >> 8);
    public byte B => (byte)_packed;

    public static ColorARGB FromArgb(uint value) => new ColorARGB(value);

    public static ColorARGB FromArgb(byte red, byte green, byte blue) => FromArgb(255, red, green, blue);

    public static ColorARGB FromArgb(byte alpha, byte red, byte green, byte blue)
        => new ColorARGB(((uint)alpha << 24) | ((uint)red << 16) | ((uint)green << 8) | blue);

    /// <summary>The given colour with a different alpha.</summary>
    public static ColorARGB FromArgb(byte alpha, ColorARGB baseColor)
        => new ColorARGB(((uint)alpha << 24) | (baseColor._packed & 0x00FFFFFF));

    public bool Equals(ColorARGB other) => _packed == other._packed;
    public override bool Equals(object obj) => obj is ColorARGB other && Equals(other);
    public override int GetHashCode() => _packed.GetHashCode();

    public static bool operator ==(ColorARGB left, ColorARGB right) => left._packed == right._packed;
    public static bool operator !=(ColorARGB left, ColorARGB right) => left._packed != right._packed;

    internal uint Packed => _packed;
    internal Argb ToArgb() => new Argb(_packed);
    internal static ColorARGB From(Argb colour) => new ColorARGB(colour.Packed);
}
