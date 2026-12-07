using System;
using System.Collections.Generic;

namespace MelonLoader.Assertions;

/// <summary>
/// Assertion helpers from the MelonLoader API. A failed assertion throws
/// <see cref="LemonAssertException"/>, or logs it when the caller asks not to throw.
/// </summary>
public static class LemonAssert
{
    public static void IsNull<T>(T obj) => IsNull(obj, null, true);
    public static void IsNull<T>(T obj, string userMessage) => IsNull(obj, userMessage, true);
    public static void IsNull<T>(T obj, string userMessage, bool shouldThrowException)
    {
        if (!LemonAssertMapping.TestNull(obj))
            Fail("Expected a null value, but the value was not null.", userMessage, shouldThrowException);
    }

    public static void IsNotNull<T>(T obj) => IsNotNull(obj, null, true);
    public static void IsNotNull<T>(T obj, string userMessage) => IsNotNull(obj, userMessage, true);
    public static void IsNotNull<T>(T obj, string userMessage, bool shouldThrowException)
    {
        if (LemonAssertMapping.TestNull(obj))
            Fail("Expected a value, but it was null.", userMessage, shouldThrowException);
    }

    public static void IsFalse(bool obj) => IsFalse(obj, null, true);
    public static void IsFalse(bool obj, string userMessage) => IsFalse(obj, userMessage, true);
    public static void IsFalse(bool obj, string userMessage, bool shouldThrowException)
    {
        if (obj)
            Fail("Expected false, but the value was true.", userMessage, shouldThrowException);
    }

    public static void IsTrue(bool obj) => IsTrue(obj, null, true);
    public static void IsTrue(bool obj, string userMessage) => IsTrue(obj, userMessage, true);
    public static void IsTrue(bool obj, string userMessage, bool shouldThrowException)
    {
        if (!obj)
            Fail("Expected true, but the value was false.", userMessage, shouldThrowException);
    }

    public static void IsEqual<T>(T obj, T obj2) => IsEqual(obj, obj2, null, true);
    public static void IsEqual<T>(T obj, T obj2, string userMessage) => IsEqual(obj, obj2, userMessage, true);
    public static void IsEqual<T>(T obj, T obj2, string userMessage, bool shouldThrowException)
    {
        if (!LemonAssertMapping.TestEqual(obj, obj2))
            Fail("Expected '" + obj2 + "', but the value was '" + obj + "'.", userMessage, shouldThrowException);
    }

    public static void IsNotEqual<T>(T obj, T obj2) => IsNotEqual(obj, obj2, null, true);
    public static void IsNotEqual<T>(T obj, T obj2, string userMessage) => IsNotEqual(obj, obj2, userMessage, true);
    public static void IsNotEqual<T>(T obj, T obj2, string userMessage, bool shouldThrowException)
    {
        if (LemonAssertMapping.TestEqual(obj, obj2))
            Fail("Expected a value other than '" + obj2 + "'.", userMessage, shouldThrowException);
    }

    private static void Fail(string reason, string userMessage, bool shouldThrow)
    {
        var failure = new LemonAssertException(reason, userMessage);
        if (shouldThrow)
            throw failure;

        MelonLogger.Error(failure);
    }
}

/// <summary>The exception a failed <see cref="LemonAssert"/> check produces.</summary>
public class LemonAssertException : Exception
{
    private readonly string _userMessage;

    public LemonAssertException(string exceptionMsg, string userMessage) : base(exceptionMsg)
        => _userMessage = userMessage;

    public override string Message
        => string.IsNullOrEmpty(_userMessage) ? base.Message : base.Message + "\n" + _userMessage;
}

/// <summary>
/// Lets a mod teach <see cref="LemonAssert"/> what "null" and "equal" mean for its own types,
/// for example engine objects that can be destroyed without becoming null references.
/// </summary>
public static class LemonAssertMapping
{
    private static readonly Dictionary<Type, Delegate> NullTests = new Dictionary<Type, Delegate>();
    private static readonly Dictionary<Type, Delegate> EqualityTests = new Dictionary<Type, Delegate>();

    public static void Register_IsNull<T>(Func<T, bool> method) => Register(NullTests, typeof(T), method);
    public static void Register_IsEqual<T>(Func<T, T, bool> method) => Register(EqualityTests, typeof(T), method);

    // The first registration for a type wins, as mods written for MelonLoader expect.
    private static void Register(Dictionary<Type, Delegate> table, Type type, Delegate test)
    {
        if (test == null)
            throw new NullReferenceException(nameof(test));

        lock (table)
        {
            if (!table.ContainsKey(type))
                table[type] = test;
        }
    }

    internal static bool TestNull<T>(T value)
    {
        Delegate custom;
        lock (NullTests)
            NullTests.TryGetValue(typeof(T), out custom);

        if (custom != null)
            return ((Func<T, bool>)custom)(value);
        if (value is string text)
            return string.IsNullOrEmpty(text);
        return value == null;
    }

    internal static bool TestEqual<T>(T left, T right)
    {
        Delegate custom;
        lock (EqualityTests)
            EqualityTests.TryGetValue(typeof(T), out custom);

        if (custom != null)
            return ((Func<T, T, bool>)custom)(left, right);
        if (left == null || right == null)
            return left == null && right == null;
        return left.Equals(right);
    }
}
