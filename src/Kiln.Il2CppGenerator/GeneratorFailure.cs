using System;

namespace Kiln.Il2CppGenerator;

/// <summary>
/// A problem the person at the keyboard can do something about. The message says what went wrong;
/// <see cref="Advice"/> says what to try next. Anything else that escapes the generator is a bug.
/// </summary>
internal sealed class GeneratorFailure : Exception
{
    /// <summary>The next thing to try, or null when there is nothing useful to suggest.</summary>
    public string Advice { get; }

    public GeneratorFailure(string message, string advice = null, Exception cause = null)
        : base(message, cause)
    {
        Advice = advice;
    }
}
