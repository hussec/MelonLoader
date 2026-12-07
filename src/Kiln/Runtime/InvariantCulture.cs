using System.Globalization;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Kiln.Logging;

namespace Kiln.Runtime;

/// <summary>
/// Pins every thread to the invariant culture. Mods read and write numbers as text all the time
/// (settings, save data, network payloads) and almost none of them name a culture, so on a machine set
/// to, say, German the same mod would write "1,5" where another player's copy expects "1.5".
/// </summary>
internal static class InvariantCulture
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    internal static void Install()
    {
        const BindingFlags everything = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var thread = typeof(Thread);

#if NET6_0_OR_GREATER
        // The supported route, where the runtime has one: covers threads that have not been created yet.
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentUICulture = Culture;
#endif
        // Before the setters below are disabled, so the thread we are on is covered either way.
        Thread.CurrentThread.CurrentCulture = Culture;
        Thread.CurrentThread.CurrentUICulture = Culture;

        // Some runtimes cache a culture in static fields on Thread; overwrite whatever is there.
        foreach (var field in thread.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            if (field.FieldType == typeof(CultureInfo))
                field.SetValue(null, Culture);

        // Then make it stick: reads always answer "invariant" and writes are ignored, so neither the
        // game nor a mod can move a thread to another culture later.
        var read = Lookup.Patch(typeof(InvariantCulture), nameof(AnswerInvariant));
        var write = Lookup.Patch(typeof(InvariantCulture), nameof(Ignore));

        foreach (var property in thread.GetProperties(everything))
        {
            if (property.PropertyType != typeof(CultureInfo))
                continue;

            Redirect(property.GetGetMethod(), read, property.Name);
            Redirect(property.GetSetMethod(), write, property.Name);
        }
    }

    private static void Redirect(MethodInfo accessor, HarmonyMethod prefix, string property)
    {
        if (accessor == null)
            return;

        try
        {
            Loader.Harmony.Patch(accessor, prefix: prefix);
        }
        catch (System.Exception failure)
        {
            // One accessor refusing a patch is no reason to give up on the rest.
            Log.Core.Warn("Could not pin Thread." + property + " to the invariant culture: " + failure.Message);
        }
    }

    private static bool AnswerInvariant(ref CultureInfo __result)
    {
        __result = Culture;
        return false;
    }

    private static bool Ignore() => false;
}
