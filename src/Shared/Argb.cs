#nullable disable
using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Kiln.Logging;

/// <summary>
/// A 32-bit colour packed as 0xAARRGGBB. Crosses the native boundary as a plain <see cref="uint"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct Argb : IEquatable<Argb>
{
    public readonly uint Packed;

    public Argb(uint packed) => Packed = packed;

    public Argb(byte red, byte green, byte blue, byte alpha = 255)
        => Packed = ((uint)alpha << 24) | ((uint)red << 16) | ((uint)green << 8) | blue;

    public byte A => (byte)(Packed >> 24);
    public byte R => (byte)(Packed >> 16);
    public byte G => (byte)(Packed >> 8);
    public byte B => (byte)Packed;

    /// <summary>Parses "#RRGGBB", "RRGGBB" or "#AARRGGBB". Returns false when the text is not a colour.</summary>
    public static bool TryParse(string text, out Argb colour)
    {
        colour = default;
        if (string.IsNullOrEmpty(text))
            return false;

        var hex = text[0] == '#' ? text.Substring(1) : text;
        if (hex.Length != 6 && hex.Length != 8)
            return false;
        if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            return false;

        colour = new Argb(hex.Length == 6 ? value | 0xFF000000u : value);
        return true;
    }

    /// <summary>The ANSI escape sequence that switches the terminal foreground to this colour.</summary>
    public string AnsiForeground() => "\u001b[38;2;" + R + ";" + G + ";" + B + "m";

    public const string AnsiReset = "\u001b[0m";

    /// <summary>Wraps <paramref name="text"/> so it prints in this colour and then restores the default.</summary>
    public string Paint(string text) => AnsiForeground() + text + AnsiReset;

    public bool Equals(Argb other) => Packed == other.Packed;
    public override bool Equals(object obj) => obj is Argb other && Equals(other);
    public override int GetHashCode() => (int)Packed;
    public override string ToString() => "#" + Packed.ToString("X8", CultureInfo.InvariantCulture);

    public static bool operator ==(Argb left, Argb right) => left.Packed == right.Packed;
    public static bool operator !=(Argb left, Argb right) => left.Packed != right.Packed;

    // The palette Kiln itself draws from. Mods are free to construct any colour they like.
    public static readonly Argb White = new(0xFFFFFFFF);
    public static readonly Argb Silver = new(0xFFC8C8C8);
    public static readonly Argb Grey = new(0xFF8A8A8A);
    public static readonly Argb Black = new(0xFF000000);
    public static readonly Argb Red = new(0xFFE5484D);
    public static readonly Argb Crimson = new(0xFFB3202A);
    public static readonly Argb Orange = new(0xFFF2994A);
    public static readonly Argb Amber = new(0xFFFFC53D);
    public static readonly Argb Yellow = new(0xFFF5E663);
    public static readonly Argb Green = new(0xFF46C46E);
    public static readonly Argb Lime = new(0xFFA6E22E);
    public static readonly Argb Teal = new(0xFF2BB3A3);
    public static readonly Argb Cyan = new(0xFF4FD6E0);
    public static readonly Argb Sky = new(0xFF5AA9F5);
    public static readonly Argb Blue = new(0xFF3B6FE0);
    public static readonly Argb Violet = new(0xFF8E6CEF);
    public static readonly Argb Magenta = new(0xFFD45CC3);
    public static readonly Argb Pink = new(0xFFF58BB8);
    public static readonly Argb Clay = new(0xFFC8643C);

    /// <summary>The colour Kiln uses for its own name.</summary>
    public static readonly Argb Brand = Clay;
}
