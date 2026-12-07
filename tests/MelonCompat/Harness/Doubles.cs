using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Kiln.Components;

namespace MelonCompat.Harness;

/// <summary>
/// Stands in for a Unity engine module, which cannot exist without a game. It does the one thing the
/// engine does for coroutines: runs each to its first yield when started, then one step per frame.
/// </summary>
internal sealed class EngineDouble : IEngineBridge
{
    private readonly List<IEnumerator> _running = new();

    public readonly List<string> EngineLog = new();

    public object StartCoroutine(IEnumerator routine)
    {
        if (routine.MoveNext())
            _running.Add(routine);
        return routine;
    }

    public void StopCoroutine(object token) => _running.Remove(token as IEnumerator);

    public void WriteEngineLog(string message) => EngineLog.Add(message);

    /// <summary>One frame's worth of coroutine progress.</summary>
    internal void Frame()
    {
        foreach (var routine in _running.ToArray())
            if (!routine.MoveNext())
                _running.Remove(routine);
    }
}

/// <summary>
/// Reaches the parts of Kiln that only Kiln's own start-up sequence calls. The harness plays the part
/// of that sequence (the native bootstrap and the game are what is missing), and it is a separate
/// program, so it has to ask for these by name.
/// </summary>
internal static class Internals
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    internal static Type KilnType(string fullName)
        => typeof(Kiln.KilnInfo).Assembly.GetType(fullName, true);

    internal static object Call(Type type, string method, params object[] arguments)
        => Invoke(type, null, method, arguments);

    internal static object Call(object target, string method, params object[] arguments)
        => Invoke(target.GetType(), target, method, arguments);

    internal static void Set(Type type, string property, object value)
    {
        var found = type.GetProperty(property, Any) ?? throw new MissingMemberException(type.FullName, property);
        found.SetValue(null, value, null);
    }

    internal static object Get(Type type, string member, object target = null)
    {
        var property = type.GetProperty(member, Any);
        if (property != null)
            return property.GetValue(target, null);
        var field = type.GetField(member, Any) ?? throw new MissingMemberException(type.FullName, member);
        return field.GetValue(target);
    }

    private static object Invoke(Type type, object target, string method, object[] arguments)
    {
        foreach (var candidate in type.GetMethods(Any))
        {
            if (candidate.Name != method || candidate.GetParameters().Length != arguments.Length)
                continue;

            try
            {
                return candidate.Invoke(target, arguments);
            }
            catch (TargetInvocationException wrapped) when (wrapped.InnerException != null)
            {
                // Reflection wraps whatever the method threw; the caller wants the real exception.
                throw wrapped.InnerException;
            }
        }
        throw new MissingMethodException(type.FullName, method);
    }
}

/// <summary>Passes console output through while keeping a copy to assert on.</summary>
internal sealed class Tee : TextWriter
{
    private readonly TextWriter _inner;
    private readonly StringBuilder _copy = new();

    internal Tee(TextWriter inner) => _inner = inner;

    public override Encoding Encoding => _inner.Encoding;

    public override void Write(char value)
    {
        _copy.Append(value);
        _inner.Write(value);
    }

    public override void Write(string value)
    {
        _copy.Append(value);
        _inner.Write(value);
    }

    public override void Flush() => _inner.Flush();

    internal string Text => _copy.ToString();

    internal void Clear() => _copy.Length = 0;
}
