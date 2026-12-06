using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>Where console output goes. Each platform decides how colour reaches the screen.</summary>
internal abstract class ConsoleSink
{
    /// <summary>
    /// Writes one log line. <paramref name="plainLine"/> is the same line as it appears in the
    /// log file, for consoles that cannot show colour.
    /// </summary>
    public abstract void WriteLine(in ConsoleLine line, string plainLine);

    public abstract void WriteBlankLine();
}

/// <summary>The coloured parts of a log line. The tag is absent when <see cref="HasTag"/> is false.</summary>
internal readonly ref struct ConsoleLine
{
    public required ReadOnlySpan<char> Time { get; init; }
    public required bool HasTag { get; init; }
    public required ReadOnlySpan<char> Tag { get; init; }
    public required Argb TagColour { get; init; }
    public required ReadOnlySpan<char> Text { get; init; }
    public required Argb TextColour { get; init; }
}
