#if LINUX || OSX
using System.Text;
using Kiln.Bootstrap.Native;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>Console output through the terminal (or pipe, or file) the game was started with.</summary>
internal sealed unsafe class UnixConsole : ConsoleSink
{
    private readonly int _descriptor;
    private readonly bool _colour;
    private readonly StringBuilder _line = new(256);

    private UnixConsole(int descriptor, bool colour)
    {
        _descriptor = descriptor;
        _colour = colour;
    }

    public static UnixConsole Open()
    {
        // A private duplicate keeps working when the engine closes or redirects its own stdout.
        int descriptor = Libc.Dup(Libc.StdOut);
        if (descriptor < 0)
            descriptor = Libc.StdOut;

        // Escape codes are only welcome on a terminal, and not when the user has opted out (no-color.org).
        bool colour = Libc.IsATty(descriptor) == 1
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));

        return new UnixConsole(descriptor, colour);
    }

    public override void WriteLine(in ConsoleLine line, string plainLine)
    {
        _line.Clear();

        if (_colour)
        {
            _line.Append('[');
            AnsiText.AppendPainted(_line, LogWriter.TimeColour, line.Time);
            _line.Append("] ");
            if (line.HasTag)
            {
                _line.Append('[');
                AnsiText.AppendPainted(_line, line.TagColour, line.Tag);
                _line.Append("] ");
            }
            AnsiText.AppendPainted(_line, line.TextColour, line.Text);
        }
        else
        {
            _line.Append(plainLine);
        }

        _line.Append('\n');
        Send(_line.ToString());
    }

    public override void WriteBlankLine() => Send("\n");

    private void Send(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        fixed (byte* start = bytes)
        {
            nuint offset = 0;
            while (offset < (nuint)bytes.Length)
            {
                nint written = Libc.Write(_descriptor, start + offset, (nuint)bytes.Length - offset);
                if (written <= 0)
                    return;
                offset += (nuint)written;
            }
        }
    }
}
#endif
