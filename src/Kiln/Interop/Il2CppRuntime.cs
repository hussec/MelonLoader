#if NET6_0_OR_GREATER
using System;
using System.IO;
using System.Runtime.Loader;
using Il2CppInterop.Common;
using Il2CppInterop.HarmonySupport;
using Il2CppInterop.Runtime.Startup;
using Kiln.Events;
using Kiln.Game;
using Kiln.Logging;
using Kiln.Modding;
#if OSX
using System.Reflection;
using System.Runtime.InteropServices;
#endif

namespace Kiln.Interop;

/// <summary>Brings up Il2CppInterop so managed code can call into, and be called from, the game.</summary>
internal static class Il2CppRuntime
{
    /// <summary>True once the interop runtime has started and game types can be used.</summary>
    internal static bool IsRunning { get; private set; }

    /// <summary>
    /// Starts watching for addon assemblies, so the classes in them that ask to be registered with
    /// the game are noted from the first plugin onwards. Nothing is registered until <see cref="Start"/>.
    /// </summary>
    internal static void Prepare()
        => KilnEvents.AddonAssemblyLoaded.Subscribe(OnAddonAssemblyLoaded);

    internal static void Start()
    {
        if (IsRunning)
            return;

        LoadInteropAssemblies();
#if OSX
        ResolveGameLibrary();
#endif

        var engine = GameInfo.EngineVersion;
        Il2CppInteropRuntime
            .Create(new RuntimeConfiguration
            {
                UnityVersion = new Version(engine.Major, engine.Minor, engine.Build),
                DetourProvider = new InteropDetours(),
            })
            .AddLogger(new InteropLog())
            .AddHarmonySupport()
            .Start();

        IsRunning = true;
        TypeRegistration.Open();
    }

    private static void OnAddonAssemblyLoaded(AddonAssembly addon)
    {
        if (addon?.Assembly != null)
            TypeRegistration.RequestMarked(addon.Assembly);
    }

    /// <summary>
    /// Loads every generated assembly up front instead of leaving them to be found on first use.
    /// Il2CppInterop looks game types up by name among the assemblies already in the process - and
    /// insists on finding its core library there the first time any class pointer is asked for - so
    /// an assembly that has not been touched yet would simply not exist as far as it is concerned.
    /// </summary>
    private static void LoadInteropAssemblies()
    {
        var folder = Paths.InteropAssembliesDirectory;
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException("The interop assemblies folder is missing: " + folder);

        var loaded = 0;
        foreach (var file in Directory.GetFiles(folder, "*.dll"))
        {
            try
            {
                AssemblyLoadContext.Default.LoadFromAssemblyPath(file);
                loaded++;
            }
            catch (Exception failure)
            {
                // One unreadable assembly costs the types in it, not the whole game.
                Log.Core.Warn("Could not load the interop assembly " + Path.GetFileName(file) + ": " + failure.Message);
            }
        }

        Log.Core.Debug("Loaded " + loaded + " interop assemblies");
    }

#if OSX
    /// <summary>
    /// Il2CppInterop imports from a library it calls "GameAssembly" and leaves the system to find it.
    /// On macOS the system looks in the wrong places - the library sits inside the application
    /// bundle - so the full path is supplied here.
    /// </summary>
    private static void ResolveGameLibrary()
    {
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(Il2CppInteropRuntime).Assembly, FindGameLibrary);
        }
        catch (InvalidOperationException)
        {
            // A resolver is already in place for that assembly, and only one is allowed.
        }
    }

    private static IntPtr FindGameLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath)
        => name == "GameAssembly" && Paths.GameAssemblyLibrary != null
            ? NativeLibrary.Load(Paths.GameAssemblyLibrary)
            : IntPtr.Zero;
#endif
}
#endif
