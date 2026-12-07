#if NET6_0_OR_GREATER
using System;
using Kiln.Logging;
using Microsoft.Extensions.Logging;

namespace Kiln.Interop;

/// <summary>Sends what Il2CppInterop has to say to Kiln's log, under its own tag.</summary>
internal sealed class InteropLog : ILogger
{
    private static readonly Logger Output = new Logger("Il2CppInterop", Argb.Silver);

    public IDisposable BeginScope<TState>(TState state) => Scope.Instance;

    public bool IsEnabled(LogLevel level) => level switch
    {
        LogLevel.None => false,
        // Its trace and debug output is plentiful and only of use when chasing a problem.
        LogLevel.Trace or LogLevel.Debug => Kiln.Logging.Log.DebugEnabled,
        _ => true,
    };

    public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
    {
        if (!IsEnabled(level))
            return;

        // The library's formatters ignore the exception, which is usually the part worth reading.
        var text = formatter != null ? formatter(state, exception) : state?.ToString();
        if (exception != null)
            text = string.IsNullOrEmpty(text) ? exception.ToString() : text + Environment.NewLine + exception;

        switch (level)
        {
            case LogLevel.Trace:
            case LogLevel.Debug:
                Output.Debug(text);
                break;
            case LogLevel.Warning:
                Output.Warn(text);
                break;
            case LogLevel.Error:
            case LogLevel.Critical:
                Output.Error(text);
                break;
            default:
                Output.Info(text);
                break;
        }
    }

    private sealed class Scope : IDisposable
    {
        internal static readonly Scope Instance = new();

        public void Dispose()
        {
        }
    }
}
#endif
