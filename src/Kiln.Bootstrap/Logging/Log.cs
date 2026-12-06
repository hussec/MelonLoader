using Kiln.Hosting;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>The bootstrap's own voice in the log.</summary>
internal static class Log
{
    private const string Tag = "Kiln.Bootstrap";

    private static readonly Argb TagColour = Argb.Brand;
    private static readonly Argb TextColour = Argb.Silver;
    private static readonly Argb DetailColour = Argb.Grey;

    /// <summary>Set from <c>loader.debug</c>. Detail lines are discarded while this is off.</summary>
    public static bool Verbose { get; set; }

    public static void Info(string message) => Write(LogSeverity.Info, TextColour, message);

    public static void Warning(string message) => Write(LogSeverity.Warning, TextColour, message);

    public static void Error(string message) => Write(LogSeverity.Error, TextColour, message);

    /// <summary>Step-by-step detail that only matters when diagnosing the loader itself.</summary>
    public static void Detail(string message)
    {
        if (Verbose)
            Write(LogSeverity.Info, DetailColour, message);
    }

    private static void Write(LogSeverity severity, Argb colour, string message)
        => LogWriter.Write(severity, colour, message, hasTag: true, TagColour, Tag);
}
