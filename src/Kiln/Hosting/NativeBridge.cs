using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Kiln.Logging;
using Kiln.Native;
using Kiln.Resolving;

namespace Kiln.Hosting;

/// <summary>
/// The managed end of the link to the native bootstrap. The bootstrap finds this type by name
/// (see <see cref="Bridge"/>) and calls <see cref="Attach"/> once the game's runtime is up.
/// </summary>
internal static unsafe class NativeBridge
{
    private static HookFn _hookAttach;
    private static HookFn _hookDetach;
    private static LogWriteFn _logWrite;
    private static ConfigReadFn _configRead;
    private static FlagFn _consoleOwned;
    private static SignalFn _monoInstallHooks;
    private static PointerFn _monoDomain;
    private static PointerFn _monoRuntime;

    /// <summary>False when Kiln.dll was loaded by something other than the bootstrap (tools, tests).</summary>
    internal static bool IsAttached { get; private set; }

    internal static NativeModule Bootstrap { get; private set; }

    /// <summary>
    /// Entry point. Returns null on success and the failure text otherwise: some Mono builds lose
    /// exceptions thrown through mono_runtime_invoke, so the error has to travel as a return value.
    /// </summary>
    internal static string Attach(IntPtr bootstrap)
    {
        try
        {
            Bind(bootstrap);
            KilnConfig.Active = KilnConfig.FromHandoff(ReadConfig());
            IsAttached = true;
        }
        catch (Exception failure)
        {
            return "Could not connect to the bootstrap: " + failure;
        }

        try
        {
            Loader.Initialise();
            return null;
        }
        catch (Exception failure)
        {
            Log.Core.Error("Kiln failed to initialise.", failure);
            return failure.ToString();
        }
    }

    /// <summary>
    /// Second phase: the engine is running and it is safe to load mods. On Il2Cpp the bootstrap calls this
    /// through the pointer handed out by the native host; on Mono a Harmony patch on Unity gets us here.
    /// </summary>
    internal static void Start()
    {
        try
        {
            Loader.Start();
        }
        catch (Exception failure)
        {
            Log.Core.Error("Kiln failed to start.", failure);
        }
    }

    /// <summary>Called by the bootstrap's Mono assembly-search hook.</summary>
    internal static Assembly ResolveAssembly(string name, ushort major, ushort minor, ushort build, ushort revision)
    {
        try
        {
            return AssemblyProbe.Resolve(name, new Version(major, minor, build, revision));
        }
        catch
        {
            // Returning null lets Mono carry on with its own search; throwing here would take the game down.
            return null;
        }
    }

    private static void Bind(IntPtr bootstrap)
    {
        var module = new NativeModule(bootstrap);
        _hookAttach = module.GetFunction<HookFn>(Bridge.HookAttach);
        _hookDetach = module.GetFunction<HookFn>(Bridge.HookDetach);
        _logWrite = module.GetFunction<LogWriteFn>(Bridge.LogWrite);
        _configRead = module.GetFunction<ConfigReadFn>(Bridge.ConfigRead);
        _consoleOwned = module.GetFunction<FlagFn>(Bridge.ConsoleOwned);
        _monoInstallHooks = module.GetFunction<SignalFn>(Bridge.MonoInstallHooks);
        _monoDomain = module.GetFunction<PointerFn>(Bridge.MonoDomain);
        _monoRuntime = module.GetFunction<PointerFn>(Bridge.MonoRuntime);
        Bootstrap = module;
    }

    private static string ReadConfig()
    {
        var needed = _configRead(IntPtr.Zero, 0);
        if (needed <= 0)
            return null;

        var buffer = Marshal.AllocHGlobal(needed * sizeof(char));
        try
        {
            _configRead(buffer, needed);
            return Marshal.PtrToStringUni(buffer, needed);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    // ---- calls into the bootstrap ----------------------------------------------------------

    /// <summary>
    /// Redirects the function at <paramref name="target"/> to <paramref name="detour"/> and returns the
    /// address to call for the original behaviour.
    /// </summary>
    internal static IntPtr HookAttach(IntPtr target, IntPtr detour)
    {
        RequireAttached();
        var slot = target;
        _hookAttach(&slot, detour);
        return slot;
    }

    internal static void HookDetach(IntPtr target, IntPtr detour)
    {
        RequireAttached();
        var slot = target;
        _hookDetach(&slot, detour);
    }

    internal static void WriteLog(LogSeverity severity, Argb textColour, string text, Argb tagColour, string tag)
    {
        if (_logWrite == null)
        {
            // Not hosted by the bootstrap: keep the output visible rather than dropping it.
            Console.WriteLine(text == null ? "" : tag == null ? text : "[" + tag + "] " + text);
            return;
        }

        _logWrite((int)severity, textColour.Packed, text, text?.Length ?? 0, tagColour.Packed, tag, tag?.Length ?? 0);
    }

    /// <summary>True when the bootstrap opened its own console window (as opposed to inheriting a terminal).</summary>
    internal static bool ConsoleOwned => _consoleOwned != null && _consoleOwned() != 0;

    internal static void InstallMonoHooks() => _monoInstallHooks?.Invoke();

    internal static IntPtr MonoDomain => _monoDomain == null ? IntPtr.Zero : _monoDomain();

    internal static IntPtr MonoRuntime => _monoRuntime == null ? IntPtr.Zero : _monoRuntime();

    private static void RequireAttached()
    {
        if (_hookAttach == null)
            throw new InvalidOperationException("Native hooks need the Kiln bootstrap, which is not attached to this process.");
    }
}
