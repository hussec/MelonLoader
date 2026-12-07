using System;
using System.Reflection;
using Kiln.Hosting;
using Kiln.Logging;
using MelonLoader;
using MelonLoader.Logging;

namespace Kiln.MelonCompat;

/// <summary>The one place where MelonLoader-style log calls are turned into Kiln log lines.</summary>
internal static class LogBridge
{
    // Lines that belong to no mod: Kiln prints them without a tag.
    private static readonly Logger Untagged = new Logger(null, Log.DefaultText);

    internal static void Connect() => Log.Written += Relay;

    internal static string Text(object value) => value?.ToString() ?? "null";

    internal static Logger Named(string name) => string.IsNullOrEmpty(name) ? Untagged : new Logger(name);

    /// <summary>The logger of the mod that owns <paramref name="caller"/>, or the untagged one.</summary>
    private static Logger For(Assembly caller)
    {
        // Calls made by this layer on a mod's behalf carry no useful caller.
        if (caller == null || caller == typeof(LogBridge).Assembly)
            return Untagged;

        return Log.For(caller);
    }

    internal static void Message(Assembly caller, ColorARGB colour, string text) => Message(For(caller), colour, text);
    internal static void Warning(Assembly caller, string text) => Warning(For(caller), text);
    internal static void Error(Assembly caller, string text) => Error(For(caller), text);

    internal static void Message(Logger logger, ColorARGB colour, string text)
        => (logger ?? Untagged).Info(colour.ToArgb(), text ?? "null");

    internal static void Warning(Logger logger, string text) => (logger ?? Untagged).Warn(text ?? "null");
    internal static void Error(Logger logger, string text) => (logger ?? Untagged).Error(text ?? "null");
    internal static void Blank() => Untagged.Blank();

    internal static void BigError(Logger logger, string text)
    {
        var rule = new string('=', 50);
        Error(logger, rule);
        foreach (var line in (text ?? "null").Split('\n'))
            Error(logger, line.TrimEnd('\r'));
        Error(logger, rule);
    }

    // Feeds the MelonLogger callback events from Kiln's log, so a mod that mirrors the log (to an
    // in-game console, say) sees every line and not only the ones written through this layer.
    private static void Relay(LogEntry entry)
    {
        if (entry.Text == null)
            return;

        switch (entry.Severity)
        {
            case LogSeverity.Warning:
                MelonLogger.RaiseWarning(entry.Tag, entry.Text);
                break;
            case LogSeverity.Error:
                MelonLogger.RaiseError(entry.Tag, entry.Text);
                break;
            default:
                MelonLogger.RaiseMessage(ColorARGB.From(entry.TagColour), ColorARGB.From(entry.TextColour), entry.Tag, entry.Text);
                break;
        }
    }
}
