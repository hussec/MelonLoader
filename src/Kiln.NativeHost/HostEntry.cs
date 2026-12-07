using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Kiln.Hosting;

namespace Kiln.NativeHost;

/// <summary>
/// Where the bootstrap enters managed code in an Il2Cpp game. All this does is get Kiln.dll loaded
/// under the right conditions and hand over to it.
/// </summary>
internal static unsafe class HostEntry
{
    private const int Succeeded = 0;
    private const int CoreFailed = 1;
    private const int HostFailed = 2;

    private static string _folder;

    /// <summary>
    /// Called once by the bootstrap. <paramref name="bootstrap"/> is its own library handle;
    /// <paramref name="startFunction"/> receives the function to call when the engine is ready for
    /// mods. Returns zero when Kiln has initialised.
    /// </summary>
    [UnmanagedCallersOnly]
    private static int Boot(IntPtr bootstrap, IntPtr* startFunction)
    {
        try
        {
            // The .NET host loads the assembly it is given into a load context of its own. Kiln,
            // and every mod after it, must live in the default one, or each would see a separate
            // copy of the other's types. So this assembly is loaded a second time, into the
            // default context, and that copy does the work.
            var here = typeof(HostEntry).Assembly;
            if (AssemblyLoadContext.GetLoadContext(here) == AssemblyLoadContext.Default)
                return BootInDefaultContext(bootstrap, (IntPtr)startFunction);

            var twin = AssemblyLoadContext.Default.LoadFromAssemblyPath(here.Location);
            var entry = twin.GetType(typeof(HostEntry).FullName, true)
                .GetMethod(nameof(BootInDefaultContext), BindingFlags.NonPublic | BindingFlags.Static);
            return (int)entry.Invoke(null, new object[] { bootstrap, (IntPtr)startFunction });
        }
        catch (Exception failure)
        {
            // Nothing of Kiln can be relied on here, its log included, which leaves the process's
            // error stream. The bootstrap reports the non-zero result in its own log.
            Console.Error.WriteLine("Kiln's managed host failed: " + failure);
            return HostFailed;
        }
    }

    private static int BootInDefaultContext(IntPtr bootstrap, IntPtr startFunction)
    {
        _folder = Path.GetDirectoryName(typeof(HostEntry).Assembly.Location);

        // No dependency list is shipped: whatever sits next to this file is fair game. This has to
        // be in place before the first mention of a type from Kiln.dll is compiled, which is why
        // the rest lives in a method of its own that is never inlined into this one.
        AssemblyLoadContext.Default.Resolving += FindBesideHost;

        return AttachCore(bootstrap, (IntPtr*)startFunction);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int AttachCore(IntPtr bootstrap, IntPtr* startFunction)
    {
        *startFunction = (IntPtr)(delegate* unmanaged<void>)&Start;

        var problem = NativeBridge.Attach(bootstrap);
        if (problem == null)
            return Succeeded;

        // Once the connection to the bootstrap exists, the core has written the failure to the
        // log itself. Before that, the error stream is the only place left to put it.
        if (!NativeBridge.IsAttached)
            Console.Error.WriteLine("Kiln could not initialise: " + problem);
        return CoreFailed;
    }

    [UnmanagedCallersOnly]
    private static void Start() => NativeBridge.Start();

    private static Assembly FindBesideHost(AssemblyLoadContext context, AssemblyName name)
    {
        var candidate = Path.Combine(_folder, name.Name + ".dll");
        return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
    }
}
