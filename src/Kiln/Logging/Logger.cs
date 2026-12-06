using System;
using Kiln.Hosting;

namespace Kiln.Logging;

/// <summary>
/// A named source of log lines. Every addon gets one; create more for subsystems that deserve their own tag.
/// </summary>
public sealed class Logger
{
    /// <summary>The text shown in brackets before each line. Null for untagged output.</summary>
    public string Tag { get; }

    /// <summary>Colour of the tag in the console.</summary>
    public Argb Colour { get; }

    public Logger(string tag) : this(tag, Argb.Sky) { }

    public Logger(string tag, Argb colour)
    {
        Tag = string.IsNullOrEmpty(tag) ? null : tag;
        Colour = colour;
    }

    public void Info(string message) => Log.Emit(LogSeverity.Info, Log.DefaultText, message, this);
    public void Info(Argb colour, string message) => Log.Emit(LogSeverity.Info, colour, message, this);
    public void Info(object value) => Info(Describe(value));
    public void Info(string format, params object[] args) => Info(string.Format(format, args));

    public void Warn(string message) => Log.Emit(LogSeverity.Warning, Argb.Amber, message, this);
    public void Warn(object value) => Warn(Describe(value));
    public void Warn(string format, params object[] args) => Warn(string.Format(format, args));

    public void Error(string message) => Log.Emit(LogSeverity.Error, Argb.Red, message, this);
    public void Error(object value) => Error(Describe(value));
    public void Error(string format, params object[] args) => Error(string.Format(format, args));

    /// <summary>Logs a message followed by the full exception, stack trace included.</summary>
    public void Error(string message, Exception exception)
        => Error(exception == null ? message : message + Environment.NewLine + exception);

    /// <summary>Only written when <c>loader.debug</c> is switched on.</summary>
    public void Debug(string message)
    {
        if (Log.DebugEnabled)
            Log.Emit(LogSeverity.Info, Argb.Grey, message, this);
    }

    public void Debug(string format, params object[] args)
    {
        if (Log.DebugEnabled)
            Debug(string.Format(format, args));
    }

    /// <summary>Writes an empty line, which keeps long start-up sections readable.</summary>
    public void Blank() => Log.Emit(LogSeverity.Info, Log.DefaultText, null, null);

    private static string Describe(object value) => value?.ToString() ?? "null";
}
