using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kiln;

/// <summary>
/// The game's command line, parsed into named options.
/// Accepts <c>--name</c>, <c>-name</c>, <c>--name=value</c> and <c>--name value</c>. Names are case-insensitive.
/// </summary>
public static class LaunchArgs
{
    private static readonly List<KeyValuePair<string, string>> Parsed = Parse(SafeCommandLine());

    /// <summary>Every option in the order it was given. The value is null for bare switches.</summary>
    public static ReadOnlyCollection<KeyValuePair<string, string>> All => Parsed.AsReadOnly();

    public static bool Has(string name) => IndexOf(name) >= 0;

    /// <summary>The value given for <paramref name="name"/>, or null when absent or valueless.</summary>
    public static string Get(string name)
    {
        var index = IndexOf(name);
        return index < 0 ? null : Parsed[index].Value;
    }

    public static bool TryGet(string name, out string value)
    {
        value = Get(name);
        return value != null;
    }

    private static int IndexOf(string name)
    {
        if (string.IsNullOrEmpty(name))
            return -1;

        var wanted = name.TrimStart('-');
        for (var i = 0; i < Parsed.Count; i++)
            if (string.Equals(Parsed[i].Key, wanted, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static string[] SafeCommandLine()
    {
        try
        {
            return Environment.GetCommandLineArgs() ?? new string[0];
        }
        catch
        {
            // Some embedded runtimes cannot report a command line at all.
            return new string[0];
        }
    }

    internal static List<KeyValuePair<string, string>> Parse(string[] raw)
    {
        var result = new List<KeyValuePair<string, string>>();

        // Index 0 is the executable.
        for (var i = 1; i < raw.Length; i++)
        {
            var token = raw[i];
            if (string.IsNullOrEmpty(token) || token[0] != '-')
                continue;

            var name = token.TrimStart('-');
            if (name.Length == 0)
                continue;

            string value = null;
            var equals = name.IndexOf('=');
            if (equals >= 0)
            {
                value = name.Substring(equals + 1);
                name = name.Substring(0, equals);
            }
            else if (i + 1 < raw.Length && !string.IsNullOrEmpty(raw[i + 1]) && raw[i + 1][0] != '-')
            {
                value = raw[++i];
            }

            result.Add(new KeyValuePair<string, string>(name, value));
        }

        return result;
    }
}
