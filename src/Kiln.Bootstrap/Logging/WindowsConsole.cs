#if WINDOWS
using System.Text;
using Kiln.Bootstrap.Native;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>
/// The console on Windows. A game is a windowed program and normally has none, so one is
/// created; if the game was started with its output redirected, that destination is used instead.
/// </summary>
internal sealed unsafe class WindowsConsole : ConsoleSink
{
    private enum Rendering
    {
        /// <summary>Not a console at all (a file or pipe): plain UTF-8.</summary>
        Plain,
        /// <summary>A console that understands escape sequences.</summary>
        Escapes,
        /// <summary>A console limited to the sixteen classic colours, as under older Wine.</summary>
        Attributes,
    }

    private const ushort ColourMask = 0x000F;

    private readonly nint _handle;
    private readonly Rendering _rendering;
    private readonly ushort _restingAttributes;
    private readonly StringBuilder _line = new(256);

    private WindowsConsole(nint handle, Rendering rendering, ushort restingAttributes)
    {
        _handle = handle;
        _rendering = rendering;
        _restingAttributes = restingAttributes;
    }

    /// <summary>True when the console window was created by Kiln rather than inherited.</summary>
    public static bool OwnsWindow { get; private set; }

    public static WindowsConsole? Open(bool alwaysOnTop)
    {
        nint window = Win32.GetConsoleWindow();
        nint output = Win32.GetStdHandle(Win32.StdOutputHandle);
        bool outputUsable = output != 0 && output != Win32.InvalidHandle;

        // Wine hands every process an output handle even when there is nowhere for it to go,
        // so there a window is wanted regardless.
        if (window == 0 && (!outputUsable || Win32.IsWine))
        {
            if (Win32.AllocConsole() == 0 || (window = Win32.GetConsoleWindow()) == 0)
                return null;

            OwnsWindow = true;
            if (alwaysOnTop)
                Win32.SetWindowPos(window, Win32.HwndTopMost, 0, 0, 0, 0, Win32.SwpNoMove | Win32.SwpNoSize);

            // Our own handle on the new console, independent of whatever the engine does to the
            // process-wide standard handles.
            fixed (char* name = "CONOUT$")
            {
                nint console = Win32.CreateFile(name, Win32.GenericRead | Win32.GenericWrite,
                    Win32.FileShareRead | Win32.FileShareWrite, 0, Win32.OpenExisting, 0, 0);
                if (console != 0 && console != Win32.InvalidHandle)
                    output = console;
                else
                    output = Win32.GetStdHandle(Win32.StdOutputHandle);
            }
        }

        if (output == 0 || output == Win32.InvalidHandle)
            return null;

        uint mode;
        if (Win32.GetConsoleMode(output, &mode) == 0)
            return new WindowsConsole(output, Rendering.Plain, 0);

        // Mods and the runtimes write UTF-8 bytes to the console; without this they would be
        // decoded with the system's legacy code page.
        Win32.SetConsoleOutputCP(Win32.CodePageUtf8);

        Win32.ConsoleScreenBufferInfo info;
        ushort resting = Win32.GetConsoleScreenBufferInfo(output, &info) != 0 ? info.Attributes : (ushort)0x0007;

        bool escapes = !Win32.IsWine
            && Win32.SetConsoleMode(output, mode | Win32.EnableProcessedOutput | Win32.EnableVirtualTerminalProcessing) != 0;

        return new WindowsConsole(output, escapes ? Rendering.Escapes : Rendering.Attributes, resting);
    }

    public override void WriteLine(in ConsoleLine line, string plainLine)
    {
        switch (_rendering)
        {
            case Rendering.Plain:
                SendBytes(plainLine + Environment.NewLine);
                break;

            case Rendering.Escapes:
                _line.Clear().Append('[');
                AnsiText.AppendPainted(_line, LogWriter.TimeColour, line.Time);
                _line.Append("] ");
                if (line.HasTag)
                {
                    _line.Append('[');
                    AnsiText.AppendPainted(_line, line.TagColour, line.Tag);
                    _line.Append("] ");
                }
                AnsiText.AppendPainted(_line, line.TextColour, line.Text);
                _line.Append("\r\n");
                SendText(_line.ToString());
                break;

            case Rendering.Attributes:
                SendText("[");
                SendColoured(LogWriter.TimeColour, line.Time);
                SendText("] ");
                if (line.HasTag)
                {
                    SendText("[");
                    SendColoured(line.TagColour, line.Tag);
                    SendText("] ");
                }
                // This console would print escape sequences as text, so the message goes out without them.
                _line.Clear();
                AnsiText.AppendPlain(_line, line.Text);
                SendColoured(line.TextColour, _line.ToString());
                SendText("\r\n");
                break;
        }
    }

    public override void WriteBlankLine()
    {
        if (_rendering == Rendering.Plain)
            SendBytes(Environment.NewLine);
        else
            SendText("\r\n");
    }

    private void SendColoured(Argb colour, ReadOnlySpan<char> text)
    {
        ushort attributes = (ushort)((_restingAttributes & ~ColourMask) | NearestClassicColour(colour));
        Win32.SetConsoleTextAttribute(_handle, attributes);
        SendText(text);
        Win32.SetConsoleTextAttribute(_handle, _restingAttributes);
    }

    private void SendText(ReadOnlySpan<char> text)
    {
        fixed (char* start = text)
        {
            uint written;
            Win32.WriteConsole(_handle, start, (uint)text.Length, &written, 0);
        }
    }

    private void SendBytes(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        fixed (byte* start = bytes)
        {
            uint written;
            Win32.WriteFile(_handle, start, (uint)bytes.Length, &written, 0);
        }
    }

    /// <summary>
    /// Maps a colour onto the console's four attribute bits: blue, green, red and "bright".
    /// A channel counts when it is clearly lit; the bright bit when any channel is past half way.
    /// </summary>
    private static ushort NearestClassicColour(Argb colour)
    {
        int bits = 0;
        if (colour.B >= 0x60) bits |= 0x1;
        if (colour.G >= 0x60) bits |= 0x2;
        if (colour.R >= 0x60) bits |= 0x4;
        if (Math.Max(colour.R, Math.Max(colour.G, colour.B)) >= 0xA0) bits |= 0x8;

        // Black on a black console is unreadable; fall back to the dim grey.
        return (ushort)(bits == 0 ? 0x8 : bits);
    }
}
#endif
