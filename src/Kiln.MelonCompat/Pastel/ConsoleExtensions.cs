using System;
using System.Globalization;
using System.Text;
using MelonLoader.Logging;

namespace MelonLoader.Pastel;

/// <summary>
/// Wraps text in 24-bit ANSI colour sequences, for mods that colour parts of a log line themselves.
/// </summary>
public static class ConsoleExtensions
{
    private const string Reset = "\u001b[0m";
    private const string Foreground = "38";
    private const string Background = "48";

    // The convention at no-color.org: any value of NO_COLOR means the user wants plain text.
    private static bool _enabled = Environment.GetEnvironmentVariable("NO_COLOR") == null;

    /// <summary>Turns colouring on. Strings coloured from now on carry escape sequences.</summary>
    public static void Enable() => _enabled = true;

    /// <summary>Turns colouring off. The Pastel methods then return their input unchanged.</summary>
    public static void Disable() => _enabled = false;

    public static string Pastel(this string input, ColorARGB color) => Wrap(input, color, Foreground);
    public static string Pastel(this string input, string hexColor) => Wrap(input, FromHex(hexColor), Foreground);
    public static string PastelBg(this string input, ColorARGB color) => Wrap(input, color, Background);
    public static string PastelBg(this string input, string hexColor) => Wrap(input, FromHex(hexColor), Background);

    private static string Wrap(string input, ColorARGB colour, string plane)
    {
        if (!_enabled)
            return input;

        string start = "\u001b[" + plane + ";2;" + colour.R + ";" + colour.G + ";" + colour.B + "m";
        input = input ?? "";

        // Text that was already coloured ends with a reset, which would end this colour too. Starting
        // it again after each inner reset lets the rest of the string keep the outer colour.
        var result = new StringBuilder(start);
        int position = 0;
        while (true)
        {
            int reset = input.IndexOf(Reset, position, StringComparison.Ordinal);
            if (reset < 0)
                break;

            int after = reset + Reset.Length;
            result.Append(input, position, after - position);
            if (after < input.Length)
                result.Append(start);
            position = after;
        }
        result.Append(input, position, input.Length - position);

        if (position == 0 || position < input.Length)
            result.Append(Reset);
        return result.ToString();
    }

    private static ColorARGB FromHex(string hex)
    {
        hex = (hex ?? "").Trim().TrimStart('#');
        int rgb = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ColorARGB.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }
}
