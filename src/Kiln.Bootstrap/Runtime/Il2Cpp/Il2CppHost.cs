using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;
using Kiln.Bootstrap.Runtime.CoreClr;

namespace Kiln.Bootstrap.Runtime.Il2Cpp;

/// <summary>
/// Il2Cpp games contain no managed runtime, so Kiln brings its own: once Il2Cpp is up, CoreCLR
/// is started beside it and the managed host loaded there. The host is told to begin when the
/// engine first announces a scene, which is the earliest point at which mods can use the engine.
/// </summary>
internal static unsafe class Il2CppHost
{
    private static delegate* unmanaged[Cdecl]<byte*, nint> s_init;
    private static delegate* unmanaged[Cdecl]<nint, nint, void**, nint*, nint> s_runtimeInvoke;
    private static delegate* unmanaged[Cdecl]<nint, byte*> s_methodGetName;

    private static int s_initialised;
    private static bool s_awaitingFirstScene;

    /// <summary>The replacement for an Il2Cpp export, or zero for exports Kiln does not intercept.</summary>
    public static nint DetourFor(string symbol) => symbol switch
    {
        "il2cpp_init" => (nint)(delegate* unmanaged[Cdecl]<byte*, nint>)&OnInit,
        "il2cpp_runtime_invoke" => (nint)(delegate* unmanaged[Cdecl]<nint, nint, void**, nint*, nint>)&OnRuntimeInvoke,
        _ => 0,
    };

    public static bool Bind(nint module)
    {
        s_init = (delegate* unmanaged[Cdecl]<byte*, nint>)Symbols.Find(module, "il2cpp_init");
        s_runtimeInvoke = (delegate* unmanaged[Cdecl]<nint, nint, void**, nint*, nint>)Symbols.Find(module, "il2cpp_runtime_invoke");
        s_methodGetName = (delegate* unmanaged[Cdecl]<nint, byte*>)Symbols.Find(module, "il2cpp_method_get_name");

        if (s_init != null && s_runtimeInvoke != null && s_methodGetName != null)
            return true;

        Log.Error("The game's Il2Cpp library lacks il2cpp_init, il2cpp_runtime_invoke or il2cpp_method_get_name. Kiln cannot load into it and the game will start without mods.");
        return false;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnInit(byte* domainName)
    {
        if (Interlocked.Exchange(ref s_initialised, 1) != 0)
            return s_init(domainName);

        StandardStreams.RevealToRuntime();
        Log.Detail("Il2Cpp is initialising.");

        nint domain = s_init(domainName);

        try
        {
            s_awaitingFirstScene = CoreClrHost.Boot();
        }
        catch (Exception problem)
        {
            Log.Error($"Starting the .NET runtime failed: {problem}");
        }

        return domain;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnRuntimeInvoke(nint method, nint target, void** arguments, nint* exception)
    {
        nint result = s_runtimeInvoke(method, target, arguments, exception);

        if (s_awaitingFirstScene && method != 0
            && NativeText.SpanOf(s_methodGetName(method)).IndexOf("Internal_ActiveSceneChanged"u8) >= 0)
        {
            s_awaitingFirstScene = false;
            Log.Detail("The first scene is active; starting the managed host.");
            CoreClrHost.Start();
        }

        return result;
    }
}
