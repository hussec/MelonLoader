using System;
using System.Collections.Generic;

namespace Kiln.Tests;

/// <summary>The whole test framework: named checks, grouped into sections, counted at the end.</summary>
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
        => That(EqualityComparer<T>.Default.Equals(expected, actual), what + " (expected " + Show(expected) + ", got " + Show(actual) + ")");

    internal static void Throws<TException>(Action action, string what) where TException : Exception
    {
        try
        {
            action();
            That(false, what + " (nothing was thrown)");
        }
        catch (TException)
        {
            That(true, what);
        }
        catch (Exception other)
        {
            That(false, what + " (threw " + other.GetType().Name + " instead)");
        }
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
