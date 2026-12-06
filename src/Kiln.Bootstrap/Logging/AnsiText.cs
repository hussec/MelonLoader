using System.Text;
using Kiln.Logging;

namespace Kiln.Bootstrap.Logging;

/// <summary>Terminal escape sequences: writing the ones Kiln uses and removing any that arrive in a message.</summary>
internal static class AnsiText
{
    private const char Escape = '\u001b';
    private const char Bell = '\u0007';

    /// <summary>
    /// Appends <paramref name="text"/> without the escape sequences it contains. Colour changes
    /// (CSI), window title and hyperlink strings (OSC), and the short two- and three-character
    /// forms are all recognised, so nothing a terminal would have swallowed reaches the log file.
    /// </summary>
    public static void AppendPlain(StringBuilder output, ReadOnlySpan<char> text)
    {
        while (true)
        {
            int start = text.IndexOf(Escape);
            if (start < 0)
            {
                output.Append(text);
                return;
            }

            output.Append(text[..start]);
            text = text[(start + SequenceLength(text[start..]))..];
        }
    }

    /// <summary>Length of the escape sequence at the start of <paramref name="text"/>, which begins with ESC.</summary>
    private static int SequenceLength(ReadOnlySpan<char> text)
    {
        if (text.Length < 2)
            return text.Length;

        int position = 2;
        switch (text[1])
        {
            case '[':
                // Parameter and intermediate bytes, then a single final byte.
                while (position < text.Length && text[position] is >= ' ' and <= '?')
                    position++;
                return position < text.Length && text[position] is >= '@' and <= '~' ? position + 1 : position;

            case ']':
            case 'P':
            case 'X':
            case '^':
            case '_':
                // A string that runs to BEL or to the terminator "ESC \".
                while (position < text.Length)
                {
                    if (text[position] == Bell)
                        return position + 1;
                    if (text[position] == Escape)
                        return Math.Min(position + 2, text.Length);
                    position++;
                }
                return text.Length;

            case >= ' ' and <= '/':
                // Intermediate bytes followed by one final byte, e.g. the character set selectors.
                while (position < text.Length && text[position] is >= ' ' and <= '/')
                    position++;
                return position < text.Length && text[position] is >= '0' and <= '~' ? position + 1 : position;

            default:
                return 2;
        }
    }

    /// <summary>Appends <paramref name="text"/> in the given colour and then returns to the terminal's default.</summary>
    public static void AppendPainted(StringBuilder output, Argb colour, ReadOnlySpan<char> text)
    {
        output.Append(colour.AnsiForeground()).Append(text).Append(Argb.AnsiReset);
    }
}
