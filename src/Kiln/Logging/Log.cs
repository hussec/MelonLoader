using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Kiln.Hosting;
using Kiln.Modding;

namespace Kiln.Logging;

/// <summary>One line on its way to the console and the log file.</summary>
public sealed class LogEntry
{
    public LogSeverity Severity { get; internal set; }
    public string Text { get; internal set; }
    public string Tag { get; internal set; }
    public Argb TextColour { get; internal set; }
    public Argb TagColour { get; internal set; }
    public DateTime Time { get; internal set; }
}

/// <summary>
/// Static logging for code that has no <see cref="Logger"/> to hand. Lines are attributed to the addon
/// whose assembly made the call; anything else is written without a tag.
/// </summary>
public static class Log
{
    internal static readonly Argb DefaultText = Argb.Silver;

    /// <summary>The loader's own voice.</summary>
    internal static readonly Logger Core = new Logger(KilnInfo.Name, Argb.Brand);

    private static readonly Logger Untagged = new Logger(null, Argb.Silver);

    /// <summary>Raised for every line after it has been written. Handlers must not log.</summary>
    public static event Action<LogEntry> Written;

    public static bool DebugEnabled => KilnConfig.Active.Loader.Debug;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Info(string message) => For(Assembly.GetCallingAssembly()).Info(message);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Info(Argb colour, string message) => For(Assembly.GetCallingAssembly()).Info(colour, message);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Warn(string message) => For(Assembly.GetCallingAssembly()).Warn(message);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string message) => For(Assembly.GetCallingAssembly()).Error(message);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string message, Exception exception)
        => For(Assembly.GetCallingAssembly()).Error(message, exception);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Debug(string message) => For(Assembly.GetCallingAssembly()).Debug(message);

    /// <summary>The logger that speaks for <paramref name="assembly"/>: its addon's, or an untagged one.</summary>
    public static Logger For(Assembly assembly)
    {
        if (assembly == null)
            return Untagged;
        if (assembly == typeof(Log).Assembly)
            return Core;

        var addon = AddonRegistry.FirstIn(assembly);
        return addon != null ? addon.Log : Untagged;
    }

    internal static void Emit(LogSeverity severity, Argb textColour, string text, Logger source)
    {
        var tag = source?.Tag;
        var tagColour = source?.Colour ?? Argb.Silver;

        NativeBridge.WriteLog(severity, textColour, text, tagColour, tag);

        var listeners = Written;
        if (listeners == null)
            return;

        var entry = new LogEntry
        {
            Severity = severity,
            Text = text,
            Tag = tag,
            TextColour = textColour,
            TagColour = tagColour,
            Time = DateTime.Now,
        };

        try
        {
            listeners(entry);
        }
        catch
        {
            // A broken listener must never stop the line from being logged, and logging the failure
            // from here would recurse straight back into it.
        }
    }

    /// <summary>Draws a horizontal rule in the loader's colour.</summary>
    internal static void Rule(int width = 60) => Core.Info(Argb.Brand, new string('-', width));
}
