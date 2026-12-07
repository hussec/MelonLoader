using System;
using System.Globalization;

namespace Kiln.Il2CppGenerator;

/// <summary>Turns numbers into the short phrases used in log lines.</summary>
internal static class Describe
{
    public static string Duration(TimeSpan time)
    {
        if (time.TotalSeconds < 60)
            return time.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        return (int)time.TotalMinutes + " min " + time.Seconds + " s";
    }

    public static string Size(long bytes)
    {
        const double Megabyte = 1024 * 1024;
        if (bytes < 1024)
            return bytes + " bytes";
        if (bytes < Megabyte)
            return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
        return (bytes / Megabyte).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }

    public static string Count(int number, string singular, string plural)
        => number + " " + (number == 1 ? singular : plural);
}
