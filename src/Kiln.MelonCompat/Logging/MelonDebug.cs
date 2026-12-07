using System;
using Kiln.Logging;
using Kiln.MelonCompat;

namespace MelonLoader;

/// <summary>Debug-only logging. Lines appear when Kiln runs in debug mode, under a DEBUG tag.</summary>
public static class MelonDebug
{
    private static readonly Logger DebugLog = new Logger("DEBUG", Argb.Sky);

    public static void Msg(object obj) => Write(LogBridge.Text(obj));
    public static void Msg(string txt) => Write(txt);
    public static void Msg(string txt, params object[] args) => Write(string.Format(txt, args));

    public static void Error(string txt)
    {
        if (!IsEnabled())
            return;

        DebugLog.Error(txt ?? "null");
        ErrorCallbackHandler?.Invoke(txt);
    }

    public static event Action<ConsoleColor, string> MsgCallbackHandler;
    public static event Action<string> ErrorCallbackHandler;

    public static bool IsEnabled() => Log.DebugEnabled;

    private static void Write(string text)
    {
        if (!IsEnabled())
            return;

        DebugLog.Info(text ?? "null");
        MsgCallbackHandler?.Invoke(ConsoleColours.Nearest(MelonLogger.DefaultTextColor), text);
    }
}
