#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Loader;

namespace Kiln.Runtime;

/// <summary>
/// Lets an assembly resolver answer a request with an assembly of a different name. .NET normally
/// throws when that happens, on the grounds that it must be a mistake. For a compatibility layer it is
/// the whole point: a mod built against a library that no longer exists under that name can be handed
/// the assembly that took its place.
/// </summary>
public static class AssemblyRedirects
{
    private static readonly HashSet<string> Permitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Allows requests for <paramref name="requestedName"/> (a simple assembly name) to be satisfied by
    /// whatever a resolver returns, even when that assembly is called something else. Supplying the
    /// replacement is still the resolver's job - see <see cref="Resolving.AssemblyProbe.AddResolver"/>.
    /// </summary>
    public static void Permit(string requestedName)
    {
        if (string.IsNullOrEmpty(requestedName))
            throw new ArgumentException("An assembly name is required.", nameof(requestedName));

        lock (Permitted)
            Permitted.Add(requestedName);
    }

    internal static void Install()
    {
        var validate = typeof(AssemblyLoadContext).GetMethod("ValidateAssemblyNameWithSimpleName",
                BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMemberException("AssemblyLoadContext no longer validates resolved names where this fix expects.");

        Loader.Harmony.Patch(validate, prefix: Lookup.Patch(typeof(AssemblyRedirects), nameof(SkipValidation)));
    }

    private static bool SkipValidation(Assembly assembly, string requestedSimpleName, ref Assembly __result)
    {
        if (assembly == null || requestedSimpleName == null)
            return true;

        lock (Permitted)
        {
            if (!Permitted.Contains(requestedSimpleName))
                return true;
        }

        __result = assembly;
        return false;
    }
}
#endif
