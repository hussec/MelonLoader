using System;
using System.Collections.Generic;

namespace Kiln.Il2CppGenerator.Tests;

/// <summary>Named checks, grouped into sections and counted at the end. That is the whole framework.</summary>
internal static class Check
{
    private static readonly List<string> Failures = new();
    private static string _section = "";
    private static int _passed;

    internal static void Section(string name)
    {
        _section = name;
        Console.WriteLine();
        Console.WriteLine("== " + name);
    }

    internal static void That(bool condition, string what)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine("  ok    " + what);
        }
        else
        {
            Failures.Add(_section + ": " + what);
            Console.WriteLine("  FAIL  " + what);
        }
    }

    internal static void Equal<T>(T expected, T actual, string what)
        => That(EqualityComparer<T>.Default.Equals(expected, actual), what + (EqualityComparer<T>.Default.Equals(expected, actual) ? "" : " (expected " + Show(expected) + ", got " + Show(actual) + ")"));

    internal static void Contains(string text, string fragment, string what)
        => That(text != null && text.Contains(fragment, StringComparison.Ordinal), what + (text != null && text.Contains(fragment, StringComparison.Ordinal) ? "" : " (no '" + fragment + "' in " + Show(text) + ")"));

    /// <summary>Runs <paramref name="action"/>, which must fail the way the generator reports problems to users, and returns that failure.</summary>
    internal static GeneratorFailure Fails(Action action, string what)
    {
        try
        {
            action();
            That(false, what + " (nothing was thrown)");
        }
        catch (GeneratorFailure failure)
        {
            That(true, what);
            return failure;
        }
        catch (Exception other)
        {
            That(false, what + " (threw " + other.GetType().Name + ": " + other.Message + ")");
        }

        return new GeneratorFailure("", "");
    }

    internal static int Summarise()
    {
        Console.WriteLine();
        Console.WriteLine(_passed + " passed, " + Failures.Count + " failed.");
        foreach (var failure in Failures)
            Console.WriteLine("  FAILED  " + failure);
        return Failures.Count == 0 ? 0 : 1;
    }

    private static string Show<T>(T value) => value == null ? "null" : "'" + value + "'";
}
