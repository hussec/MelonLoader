using System;
using System.Collections.Generic;

namespace MelonCompat.Harness;

/// <summary>Named checks, grouped into sections and counted at the end.</summary>
internal static class Check
{
    private static readonly List<string> Failures = new();
    private static string _section = "";
    private static int _passed;

    internal static void Section(string name)
    {
        _section = name;
        Program.Report("");
        Program.Report("== " + name);
    }

    internal static void That(bool condition, string what)
    {
        if (condition)
        {
            _passed++;
            Program.Report("  ok    " + what);
        }
        else
        {
            Failures.Add(_section + ": " + what);
            Program.Report("  FAIL  " + what);
        }
    }

    internal static void Equal<T>(T expected, T actual, string what)
    {
        // The values are only worth the space when they differ.
        var same = EqualityComparer<T>.Default.Equals(expected, actual);
        That(same, same ? what : what + "\n        expected " + Show(expected) + "\n        got      " + Show(actual));
    }

    private static string Show<T>(T value) => value == null ? "null" : "'" + value + "'";

    internal static int Summarise()
    {
        Program.Report("");
        if (Failures.Count == 0)
        {
            Program.Report(_passed + " checks passed.");
            return 0;
        }

        Program.Report(Failures.Count + " of " + (_passed + Failures.Count) + " checks FAILED:");
        foreach (var failure in Failures)
            Program.Report("  " + failure);
        return 1;
    }
}
