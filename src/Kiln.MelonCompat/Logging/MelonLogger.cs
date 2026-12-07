using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Kiln.Logging;
using Kiln.MelonCompat;
using MelonLoader.Logging;

namespace MelonLoader;

/// <summary>
/// The logging API of MelonLoader, writing through Kiln's log.
/// </summary>
/// <remarks>
/// The static methods work out which mod is calling from the calling assembly and log under that mod's
/// name and colour, the same way <c>Kiln.Logging.Log</c> does. That is why every one of them is marked
/// NoInlining and asks for the calling assembly itself rather than through a shared helper.
/// </remarks>
public partial class MelonLogger
{
    /// <summary>The colour a mod's name gets when it does not choose one. Kiln's default, not MelonLoader's.</summary>
    public static readonly ColorARGB DefaultMelonColor = ColorARGB.From(Argb.Sky);

    /// <summary>The colour of ordinary log text. Kiln's default, not MelonLoader's.</summary>
    public static readonly ColorARGB DefaultTextColor = ColorARGB.From(Kiln.Logging.Log.DefaultText);

    public MelonLogger() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, string.Format(txt, args));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ConsoleColor txt_color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ConsoleColor txt_color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ConsoleColor txt_color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), string.Format(txt, args));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ColorARGB txt_color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ColorARGB txt_color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(ColorARGB txt_color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, string.Format(txt, args));


    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, string.Format(txt, args));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ConsoleColor txt_color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ConsoleColor txt_color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ConsoleColor txt_color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(txt_color), string.Format(txt, args));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ColorARGB txt_color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ColorARGB txt_color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void MsgPastel(ColorARGB txt_color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), txt_color, string.Format(txt, args));


    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Warning(object obj) => LogBridge.Warning(Assembly.GetCallingAssembly(), LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Warning(string txt) => LogBridge.Warning(Assembly.GetCallingAssembly(), txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Warning(string txt, params object[] args) => LogBridge.Warning(Assembly.GetCallingAssembly(), string.Format(txt, args));


    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(object obj) => LogBridge.Error(Assembly.GetCallingAssembly(), LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string txt) => LogBridge.Error(Assembly.GetCallingAssembly(), txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string txt, params object[] args) => LogBridge.Error(Assembly.GetCallingAssembly(), string.Format(txt, args));


    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string txt, Exception ex) => LogBridge.Error(Assembly.GetCallingAssembly(), txt + Environment.NewLine + ex);

    /// <summary>Logs under Kiln's own untagged logger, never under the calling mod's name.</summary>
    public static void MsgDirect(ColorARGB txt_color, string txt) => LogBridge.Message((Logger)null, txt_color, txt);

    /// <summary>Same as <see cref="MsgDirect"/>; the text may carry ANSI colour codes.</summary>
    public static void MsgPastelDirect(ColorARGB txt_color, string txt) => LogBridge.Message((Logger)null, txt_color, txt);

    /// <summary>Writes a horizontal rule.</summary>
    public static void WriteLine(int length = 30) => MsgDirect(DefaultTextColor, new string('-', length));

    public static void WriteLine(ColorARGB color, int length = 30) => MsgDirect(color, new string('-', length));

    /// <summary>Writes an error that is hard to miss, under the given name.</summary>
    public static void BigError(string namesection, string txt) => LogBridge.BigError(LogBridge.Named(namesection), txt);

    internal static void WriteSpacer() => LogBridge.Blank();

    // ---- listeners ---------------------------------------------------------------------------
    // Under Kiln these fire for every line written to the log, whichever API wrote it.

    [Obsolete("MsgCallbackHandler is obsolete. Please use MsgDrawingCallbackHandler for full Color support. This will be removed in a future update.", true)]
    public static event Action<ConsoleColor, ConsoleColor, string, string> MsgCallbackHandler;

    public static event Action<ColorARGB, ColorARGB, string, string> MsgDrawingCallbackHandler;

    public static event Action<string, string> WarningCallbackHandler;

    public static event Action<string, string> ErrorCallbackHandler;

    [Obsolete] // it raises the retired console-colour event alongside the current one
    internal static void RaiseMessage(ColorARGB nameColour, ColorARGB textColour, string name, string text)
    {
        MsgCallbackHandler?.Invoke(ConsoleColours.Nearest(nameColour), ConsoleColours.Nearest(textColour), name, text);
        MsgDrawingCallbackHandler?.Invoke(nameColour, textColour, name, text);
    }

    internal static void RaiseWarning(string name, string text) => WarningCallbackHandler?.Invoke(name, text);
    internal static void RaiseError(string name, string text) => ErrorCallbackHandler?.Invoke(name, text);

    // ---- pre-0.5 names -------------------------------------------------------------------------

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, LogBridge.Text(obj));

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, txt);

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), DefaultTextColor, string.Format(txt, args));

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(ConsoleColor color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(color), LogBridge.Text(obj));

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(ConsoleColor color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(color), txt);

    [Obsolete("Log is obsolete. Please use Msg instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Log(ConsoleColor color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), ConsoleColours.ToArgb(color), string.Format(txt, args));

    [Obsolete("LogWarning is obsolete. Please use Warning instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LogWarning(string txt) => LogBridge.Warning(Assembly.GetCallingAssembly(), txt);

    [Obsolete("LogWarning is obsolete. Please use Warning instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LogWarning(string txt, params object[] args) => LogBridge.Warning(Assembly.GetCallingAssembly(), string.Format(txt, args));

    [Obsolete("LogError is obsolete. Please use Error instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LogError(string txt) => LogBridge.Error(Assembly.GetCallingAssembly(), txt);

    [Obsolete("LogError is obsolete. Please use Error instead. This will be removed in a future update.", true)]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LogError(string txt, params object[] args) => LogBridge.Error(Assembly.GetCallingAssembly(), string.Format(txt, args));

    /// <summary>A logger with a fixed name and colour, as handed to every mod through LoggerInstance.</summary>
    public partial class Instance
    {
        private readonly Logger _logger;

        public Instance(string name) : this(name, DefaultMelonColor) { }

        [Obsolete("ConsoleColor is obsolete, use the (string, Color) constructor instead. This will be removed in a future update.", true)]
        public Instance(string name, ConsoleColor color) : this(name, ConsoleColours.ToArgb(color)) { }

        // MelonLoader swaps spaces for underscores in hand-made logger names; mods rely on the look.
        public Instance(string name, ColorARGB color)
            => _logger = new Logger(name?.Replace(" ", "_"), color.ToArgb());

        /// <summary>Wraps the logger Kiln created for an addon, so a mod logs under exactly the tag Kiln shows for it.</summary>
        internal Instance(Logger logger) => _logger = logger;

        internal Logger Underlying => _logger;

        public void Msg(object obj) => LogBridge.Message(_logger, DefaultTextColor, LogBridge.Text(obj));

        public void Msg(string txt) => LogBridge.Message(_logger, DefaultTextColor, txt);

        public void Msg(string txt, params object[] args) => LogBridge.Message(_logger, DefaultTextColor, string.Format(txt, args));

        public void Msg(ConsoleColor txt_color, object obj) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), LogBridge.Text(obj));

        public void Msg(ConsoleColor txt_color, string txt) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), txt);

        public void Msg(ConsoleColor txt_color, string txt, params object[] args) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), string.Format(txt, args));

        public void Msg(ColorARGB txt_color, object obj) => LogBridge.Message(_logger, txt_color, LogBridge.Text(obj));

        public void Msg(ColorARGB txt_color, string txt) => LogBridge.Message(_logger, txt_color, txt);

        public void Msg(ColorARGB txt_color, string txt, params object[] args) => LogBridge.Message(_logger, txt_color, string.Format(txt, args));


        public void MsgPastel(object obj) => LogBridge.Message(_logger, DefaultTextColor, LogBridge.Text(obj));

        public void MsgPastel(string txt) => LogBridge.Message(_logger, DefaultTextColor, txt);

        public void MsgPastel(string txt, params object[] args) => LogBridge.Message(_logger, DefaultTextColor, string.Format(txt, args));

        public void MsgPastel(ConsoleColor txt_color, object obj) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), LogBridge.Text(obj));

        public void MsgPastel(ConsoleColor txt_color, string txt) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), txt);

        public void MsgPastel(ConsoleColor txt_color, string txt, params object[] args) => LogBridge.Message(_logger, ConsoleColours.ToArgb(txt_color), string.Format(txt, args));

        public void MsgPastel(ColorARGB txt_color, object obj) => LogBridge.Message(_logger, txt_color, LogBridge.Text(obj));

        public void MsgPastel(ColorARGB txt_color, string txt) => LogBridge.Message(_logger, txt_color, txt);

        public void MsgPastel(ColorARGB txt_color, string txt, params object[] args) => LogBridge.Message(_logger, txt_color, string.Format(txt, args));


        public void Warning(object obj) => LogBridge.Warning(_logger, LogBridge.Text(obj));

        public void Warning(string txt) => LogBridge.Warning(_logger, txt);

        public void Warning(string txt, params object[] args) => LogBridge.Warning(_logger, string.Format(txt, args));


        public void Error(object obj) => LogBridge.Error(_logger, LogBridge.Text(obj));

        public void Error(string txt) => LogBridge.Error(_logger, txt);

        public void Error(string txt, params object[] args) => LogBridge.Error(_logger, string.Format(txt, args));


        public void Error(string txt, Exception ex) => LogBridge.Error(_logger, txt + Environment.NewLine + ex);

        public void WriteSpacer() => LogBridge.Blank();
        public void WriteLine(int length = 30) => MelonLogger.WriteLine(length);
        public void WriteLine(ColorARGB color, int length = 30) => MelonLogger.WriteLine(color, length);
        public void BigError(string txt) => LogBridge.BigError(_logger, txt);
    }
}
