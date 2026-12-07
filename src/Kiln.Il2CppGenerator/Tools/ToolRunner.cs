using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kiln.Il2CppGenerator.Tools;

/// <summary>Runs a command-line tool to completion, handing its output over line by line.</summary>
internal static class ToolRunner
{
    /// <summary>Returns the tool's exit code.</summary>
    public static int Run(
        string executable,
        IEnumerable<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string> environment,
        Action<string> onOutput,
        Action<string> onError)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // One entry per argument: the runtime does the quoting, which is the only way to get paths with
        // spaces and trailing backslashes right on every system.
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        foreach (var variable in environment)
            start.Environment[variable.Key] = variable.Value;

        MakeExecutable(executable);

        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, line) => { if (line.Data != null) onOutput(line.Data); };
        process.ErrorDataReceived += (_, line) => { if (line.Data != null) onError(line.Data); };

        try
        {
            process.Start();
        }
        catch (Win32Exception problem)
        {
            throw new GeneratorFailure(
                executable + " could not be started: " + problem.Message,
                "Security software sometimes blocks or removes freshly downloaded programs. Check that the file still exists and is allowed to run, or delete it so it is fetched again.",
                problem);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        // The overload without a timeout also waits for both output streams to be read to their end.
        process.WaitForExit();
        return process.ExitCode;
    }

    private const int OwnerAllOthersReadExecute = 0x1ED; // rwxr-xr-x

    [DllImport("libc", SetLastError = true)]
    private static extern int chmod(string path, int mode);

    /// <summary>
    /// Downloads arrive without the execute bit, and without it Linux and macOS refuse to start them.
    /// Windows decides by file extension and has no such permission to grant.
    /// </summary>
    private static void MakeExecutable(string path)
    {
        if (OperatingSystem.IsWindows())
            return;

        if (chmod(path, OwnerAllOthersReadExecute) != 0)
        {
            throw new GeneratorFailure(
                "Could not mark " + path + " as executable (system error " + Marshal.GetLastWin32Error() + ").",
                "Run  chmod +x \"" + path + "\"  in a terminal and start the game again.");
        }
    }
}
