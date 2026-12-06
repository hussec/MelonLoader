using HarmonyLogger = HarmonyLib.Tools.Logger;
using Verbosity = Kiln.KilnConfig.HarmonyVerbosity;

namespace Kiln.Logging;

/// <summary>Brings Harmony's own diagnostics into Kiln's log, down to the verbosity the user asked for.</summary>
internal static class HarmonyLog
{
    private static readonly Logger Output = new Logger("Harmony", Argb.Violet);

    internal static void Install(Verbosity verbosity)
    {
        var channels = HarmonyLogger.LogChannel.None;

        // Each level includes everything quieter than itself.
        if (verbosity >= Verbosity.Error) channels |= HarmonyLogger.LogChannel.Error;
        if (verbosity >= Verbosity.Warn) channels |= HarmonyLogger.LogChannel.Warn;
        if (verbosity >= Verbosity.Info) channels |= HarmonyLogger.LogChannel.Info;
        if (verbosity >= Verbosity.Debug) channels |= HarmonyLogger.LogChannel.Debug;
        if (verbosity >= Verbosity.IL) channels |= HarmonyLogger.LogChannel.IL;

        HarmonyLogger.ChannelFilter = channels;
        if (channels != HarmonyLogger.LogChannel.None)
            HarmonyLogger.MessageReceived += OnMessage;
    }

    private static void OnMessage(object sender, HarmonyLogger.LogEventArgs args)
    {
        switch (args.LogChannel)
        {
            case HarmonyLogger.LogChannel.Error:
                Output.Error(args.Message);
                break;
            case HarmonyLogger.LogChannel.Warn:
                Output.Warn(args.Message);
                break;
            default:
                Output.Info(args.Message);
                break;
        }
    }
}
