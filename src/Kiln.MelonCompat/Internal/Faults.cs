using System;
using MelonLoader;

namespace Kiln.MelonCompat;

/// <summary>Reports exceptions thrown by mod code under the name of the mod that threw them.</summary>
internal static class Faults
{
    internal static void Report(Delegate handler, Exception failure)
    {
        var owner = handler == null ? null : MelonAssembly.GetMelonAssemblyOfMember(handler.Method, handler.Target);
        var melon = owner == null || owner.LoadedMelons.Count == 0 ? null : owner.LoadedMelons[0];
        Report(melon, failure);
    }

    internal static void Report(MelonBase melon, Exception failure)
    {
        if (melon?.LoggerInstance != null)
            melon.LoggerInstance.Error(failure);
        else
            Kiln.Logging.Log.For(typeof(Faults).Assembly).Error(failure?.ToString());
    }
}
