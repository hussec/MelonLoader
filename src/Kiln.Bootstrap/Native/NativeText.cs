using System.Runtime.InteropServices;
using System.Text;

namespace Kiln.Bootstrap.Native;

/// <summary>A managed string copied to native memory as NUL-terminated UTF-8, freed on dispose.</summary>
internal readonly unsafe ref struct Utf8Text
{
    public readonly byte* Pointer;

    public Utf8Text(string? text) => Pointer = (byte*)Marshal.StringToCoTaskMemUTF8(text);

    public void Dispose() => Marshal.FreeCoTaskMem((nint)Pointer);
}

internal static unsafe class NativeText
{
    public static string? FromUtf8(byte* text) => text == null ? null : Marshal.PtrToStringUTF8((nint)text);

    public static ReadOnlySpan<byte> SpanOf(byte* text)
        => text == null ? default : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    /// <summary>Decodes UTF-8 that came from the game. Malformed bytes become U+FFFD rather than an exception.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes);
}
