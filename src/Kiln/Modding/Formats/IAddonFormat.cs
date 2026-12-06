using System.Collections.Generic;
using System.Reflection;

namespace Kiln.Modding.Formats;

/// <summary>
/// Teaches Kiln to recognise addons written against some API. Kiln's own format reads
/// <see cref="AddonAttribute"/>; a compatibility layer registers another one that understands a
/// different loader's attributes and wraps its base classes.
/// </summary>
public interface IAddonFormat
{
    /// <summary>Shown in diagnostics, e.g. "Kiln".</summary>
    string Name { get; }

    /// <summary>
    /// Lists the addons <paramref name="assembly"/> declares in this format, without creating them.
    /// Return nothing when the assembly is not in this format.
    /// </summary>
    IEnumerable<AddonCandidate> Describe(Assembly assembly);
}

/// <summary>The formats Kiln consults, in registration order.</summary>
public static class AddonFormats
{
    private static readonly List<IAddonFormat> Registered = new List<IAddonFormat> { new KilnFormat() };

    public static void Register(IAddonFormat format)
    {
        if (format == null)
            return;

        lock (Registered)
        {
            if (!Registered.Contains(format))
                Registered.Add(format);
        }
    }

    internal static IAddonFormat[] Snapshot()
    {
        lock (Registered)
            return Registered.ToArray();
    }
}
