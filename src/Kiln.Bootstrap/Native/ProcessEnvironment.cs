namespace Kiln.Bootstrap.Native;

/// <summary>Environment variables as child processes will inherit them.</summary>
internal static class ProcessEnvironment
{
    /// <summary>Sets a variable, or removes it when <paramref name="value"/> is null or empty.</summary>
    public static void Set(string name, string? value)
    {
#if LINUX || OSX
        // .NET keeps its own copy of the environment on these systems; the C library's copy is
        // the one a spawned process receives, so both have to be changed.
        if (string.IsNullOrEmpty(value))
            Libc.UnsetEnv(name);
        else
            Libc.SetEnv(name, value, 1);
#endif
        Environment.SetEnvironmentVariable(name, string.IsNullOrEmpty(value) ? null : value);
    }
}
