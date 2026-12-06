using System.Text;
using Kiln.Hosting;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>
/// Collects what the engine writes to its own log and repeats it, line by line, in Kiln's.
/// The platform-specific half of this class intercepts the writes; this half only assembles lines.
/// </summary>
internal static partial class PlayerLogMirror
{
    private const string Tag = "Unity";

    // The engine writes long messages in pieces. A piece that never ends is cut off here.
    private const int LongestLine = 16 * 1024;

    private static readonly Argb TagColour = Argb.Teal;
    private static readonly Argb TextColour = Argb.Silver;

    private static readonly Lock Gate = new();
    private static readonly StringBuilder Pending = new(1024);

    private static bool IsPlayerLog(ReadOnlySpan<char> path)
        => path.EndsWith("Player.log", StringComparison.Ordinal) || path.EndsWith("output_log.txt", StringComparison.Ordinal);

    /// <summary>Adds a chunk of engine output, emitting every line it completes.</summary>
    private static void Feed(ReadOnlySpan<byte> chunk)
    {
        if (chunk.IsEmpty)
            return;

        lock (Gate)
        {
            Pending.Append(Encoding.UTF8.GetString(chunk));

            int consumed = 0;
            for (int i = 0; i < Pending.Length; i++)
            {
                if (Pending[i] != '\n')
                    continue;

                Emit(Pending.ToString(consumed, i - consumed));
                consumed = i + 1;
            }

            Pending.Remove(0, consumed);
            if (Pending.Length > LongestLine)
            {
                Emit(Pending.ToString());
                Pending.Clear();
            }
        }
    }

    private static void Emit(string line)
        => LogWriter.Write(LogSeverity.Info, TextColour, line.AsSpan().TrimEnd('\r'), hasTag: true, TagColour, Tag);
}
