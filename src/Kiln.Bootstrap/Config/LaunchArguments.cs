using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Config;

/// <summary>
/// The game's command line. Options may be written with one or two leading dashes, and a value
/// may follow as "--name=value" or as the next argument. Names are matched without regard to case.
/// </summary>
internal sealed class LaunchArguments
{
    private readonly string[] _arguments;

    public LaunchArguments(string[] arguments) => _arguments = arguments;

    /// <summary>The arguments of the current process, without the program name.</summary>
    public static LaunchArguments Current { get; private set; } = new([]);

#if LINUX
    /// <summary>Linux hands the arguments to the entry point, which passes them on here.</summary>
    public static unsafe void Capture(int count, byte** values)
    {
        var arguments = new List<string>();
        for (int i = 1; i < count && values != null && values[i] != null; i++)
            arguments.Add(NativeText.FromUtf8(values[i])!);
        Current = new LaunchArguments([.. arguments]);
    }
#elif OSX
    /// <summary>
    /// A library compiled ahead of time is never given the host's arguments by the runtime on
    /// macOS, so they are read from the C runtime.
    /// </summary>
    public static unsafe void Capture()
    {
        int count = *Libc.NSGetArgc();
        byte** values = *Libc.NSGetArgv();
        var arguments = new List<string>();
        for (int i = 1; i < count && values[i] != null; i++)
            arguments.Add(NativeText.FromUtf8(values[i])!);
        Current = new LaunchArguments([.. arguments]);
    }
#else
    public static void Capture()
    {
        string[] all = Environment.GetCommandLineArgs();
        Current = new LaunchArguments(all.Length > 1 ? all[1..] : []);
    }
#endif

    /// <summary>True when the option appears at all, with or without a value.</summary>
    public bool Has(string name)
    {
        foreach (string argument in _arguments)
        {
            if (Matches(argument, name, out _))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Finds the value given for an option. An option that is present without one yields false,
    /// as does a following argument that is itself an option.
    /// </summary>
    public bool TryGetValue(string name, out string value)
    {
        for (int i = 0; i < _arguments.Length; i++)
        {
            if (!Matches(_arguments[i], name, out string? inline))
                continue;

            if (inline != null)
            {
                value = inline;
                return true;
            }

            if (i + 1 < _arguments.Length && !_arguments[i + 1].StartsWith('-'))
            {
                value = _arguments[i + 1];
                return true;
            }
        }

        value = "";
        return false;
    }

    private static bool Matches(string argument, string name, out string? inlineValue)
    {
        inlineValue = null;

        ReadOnlySpan<char> body = argument;
        if (body.StartsWith("--"))
            body = body[2..];
        else if (body.StartsWith("-"))
            body = body[1..];
        else
            return false;

        int equals = body.IndexOf('=');
        ReadOnlySpan<char> key = equals < 0 ? body : body[..equals];
        if (!key.Equals(name, StringComparison.OrdinalIgnoreCase))
            return false;

        if (equals >= 0)
            inlineValue = body[(equals + 1)..].ToString();
        return true;
    }
}
