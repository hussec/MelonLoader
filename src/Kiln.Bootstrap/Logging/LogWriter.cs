using System.Globalization;
using System.Text;
using Kiln.Hosting;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>
/// The one place a log line is formatted and sent out. Everything that logs - the bootstrap,
/// the managed core through its export, the mirrored player log - ends up here.
/// </summary>
internal static class LogWriter
{
    private const string TimeFormat = "HH:mm:ss.fff";

    public static readonly Argb TimeColour = Argb.Grey;
    private static readonly Argb WarningColour = Argb.Amber;
    private static readonly Argb ErrorColour = Argb.Red;

    private static readonly Lock Gate = new();
    private static readonly StringBuilder Plain = new(256);

    private static ConsoleSink? s_console;
    private static LogFiles? s_files;
    private static bool s_hideWarnings;

    /// <summary>Lines written before this is called are dropped; nothing is open to receive them.</summary>
    public static void Open(ConsoleSink? console, LogFiles files, bool hideWarningsOnConsole)
    {
        lock (Gate)
        {
            s_console = console;
            s_files = files;
            s_hideWarnings = hideWarningsOnConsole;
        }
    }

    public static void WriteBlankLine()
    {
        lock (Gate)
        {
            s_files?.WriteLine(default);
            s_console?.WriteBlankLine();
        }
    }

    public static void Write(LogSeverity severity, Argb textColour, ReadOnlySpan<char> text,
        bool hasTag, Argb tagColour, ReadOnlySpan<char> tag)
    {
        lock (Gate)
        {
            if (s_files == null)
                return;

            Span<char> time = stackalloc char[TimeFormat.Length];
            DateTime.Now.TryFormat(time, out int timeLength, TimeFormat, CultureInfo.InvariantCulture);
            time = time[..timeLength];

            Plain.Clear().Append('[').Append(time).Append("] ");
            if (hasTag)
                Plain.Append('[').Append(tag).Append("] ");
            AnsiText.AppendPlain(Plain, text);
            string plainLine = Plain.ToString();

            s_files.WriteLine(plainLine);

            if (s_console == null || (severity == LogSeverity.Warning && s_hideWarnings))
                return;

            var line = new ConsoleLine
            {
                Time = time,
                HasTag = hasTag,
                Tag = tag,
                TagColour = tagColour,
                Text = text,
                // Problems keep their signal colours whatever the caller asked for.
                TextColour = severity switch
                {
                    LogSeverity.Error => ErrorColour,
                    LogSeverity.Warning => WarningColour,
                    _ => textColour,
                },
            };
            s_console.WriteLine(in line, plainLine);
        }
    }
}
