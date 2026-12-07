using System;
using MelonLoader.Logging;

namespace Kiln.MelonCompat;

/// <summary>
/// Converts between the sixteen console colours of the oldest MelonLoader API and full colours.
/// </summary>
internal static class ConsoleColours
{
    // Indexed by the numeric value of System.ConsoleColor.
    private static readonly ColorARGB[] Table =
    {
        ColorARGB.Black,           // Black
        ColorARGB.DarkBlue,        // DarkBlue
        ColorARGB.DarkGreen,       // DarkGreen
        ColorARGB.DarkCyan,        // DarkCyan
        ColorARGB.DarkRed,         // DarkRed
        ColorARGB.DarkMagenta,     // DarkMagenta
        ColorARGB.Goldenrod,       // DarkYellow
        ColorARGB.LightGray,       // Gray
        ColorARGB.DarkGray,        // DarkGray
        ColorARGB.CornflowerBlue,  // Blue
        ColorARGB.LimeGreen,       // Green
        ColorARGB.Cyan,            // Cyan
        ColorARGB.IndianRed,       // Red
        ColorARGB.Magenta,         // Magenta
        ColorARGB.Yellow,          // Yellow
        ColorARGB.White,           // White
    };

    internal static ColorARGB ToArgb(ConsoleColor colour)
    {
        int index = (int)colour;
        return index >= 0 && index < Table.Length ? Table[index] : ColorARGB.White;
    }

    /// <summary>The console colour closest to <paramref name="colour"/> by straight RGB distance.</summary>
    internal static ConsoleColor Nearest(ColorARGB colour)
    {
        int best = (int)ConsoleColor.White;
        int bestDistance = int.MaxValue;

        for (int i = 0; i < Table.Length; i++)
        {
            int dr = Table[i].R - colour.R, dg = Table[i].G - colour.G, db = Table[i].B - colour.B;
            int distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return (ConsoleColor)best;
    }
}
