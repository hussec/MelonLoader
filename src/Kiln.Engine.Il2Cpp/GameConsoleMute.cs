using System;
using System.Reflection;
using Kiln.Logging;

namespace Kiln.Engine;

/// <summary>
/// Points the game's own System.Console at a writer that discards everything. Whatever the game writes
/// there would otherwise land in the console window Kiln opened, in between Kiln's own lines.
/// Switched off by <c>unity.keep_noisy_logs</c>.
/// </summary>
/// <remarks>
/// Which members of the types involved survived stripping differs from game to game, so they are looked
/// up at run time rather than bound at compile time.
/// </remarks>
internal static class GameConsoleMute
{
    private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

    internal static void Apply()
    {
        // The work is done in a method of its own so that even a type missing from this game's
        // assemblies surfaces as an exception here, where it costs nothing but a warning.
        try
        {
            Redirect();
        }
        catch (Exception failure)
        {
            if (failure is TargetInvocationException && failure.InnerException != null)
                failure = failure.InnerException;

            Log.Core.Warn("The game's console output could not be silenced and may appear between Kiln's own lines: " + failure.Message);
        }
    }

    private static void Redirect()
    {
        var setOut = typeof(Il2CppSystem.Console).GetMethod("SetOut", PublicStatic);
        if (setOut == null)
            throw new MissingMethodException("Console", "SetOut");

        var writer = CreateDiscardingWriter();
        if (writer == null)
            throw new MissingMethodException("StreamWriter has no constructor that takes just a stream, with or without an encoding.");

        setOut.Invoke(null, new[] { writer });
    }

    private static object CreateDiscardingWriter()
    {
        var streamType = typeof(Il2CppSystem.IO.Stream);
        var nowhere = streamType.GetProperty("Null", PublicStatic)?.GetValue(null, null);
        if (nowhere == null)
            throw new MissingMemberException("Stream", "Null");

        var constructors = typeof(Il2CppSystem.IO.StreamWriter).GetConstructors();

        // The plain one-argument form, when the game kept it.
        foreach (var constructor in constructors)
        {
            var parameters = constructor.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType == streamType)
                return constructor.Invoke(new[] { nowhere });
        }

        // Otherwise the long form it forwards to: stream, encoding, buffer size, leave open.
        var encodingType = typeof(Il2CppSystem.Text.Encoding);
        foreach (var constructor in constructors)
        {
            var parameters = constructor.GetParameters();
            if (parameters.Length != 4
                || parameters[0].ParameterType != streamType
                || parameters[1].ParameterType != encodingType
                || parameters[2].ParameterType != typeof(int)
                || parameters[3].ParameterType != typeof(bool))
                continue;

            var utf8 = encodingType.GetProperty("UTF8", PublicStatic)?.GetValue(null, null);
            if (utf8 == null)
                throw new MissingMemberException("Encoding", "UTF8");

            return constructor.Invoke(new[] { nowhere, utf8, 1024, false });
        }

        return null;
    }
}
