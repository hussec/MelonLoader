using System;

namespace MelonLoader;

/// <summary>Enum helpers for runtimes that predate <c>Enum.HasFlag</c>.</summary>
public static class EnumExtensions
{
    /// <summary>True when every bit of <paramref name="value"/> is set in <paramref name="variable"/>.</summary>
    public static bool HasFlag(this Enum variable, Enum value)
    {
        if (variable.GetType() != value.GetType())
            throw new ArgumentException("The checked flag is not from the same type as the checked variable.");

        ulong wanted = Convert.ToUInt64(value);
        return (Convert.ToUInt64(variable) & wanted) == wanted;
    }
}
