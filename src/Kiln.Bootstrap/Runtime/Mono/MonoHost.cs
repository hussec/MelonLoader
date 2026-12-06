using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Logging;
using Kiln.Bootstrap.Native;
using Kiln.Hosting;

namespace Kiln.Bootstrap.Runtime.Mono;

/// <summary>
/// Mono games. Kiln steps in while the player initialises its runtime: it adjusts where Mono
/// looks for framework libraries, switches on the debugger when asked to, and loads the managed
/// core into the game's own domain as soon as that domain exists.
/// </summary>
internal static unsafe class MonoHost
{
    private const string DependenciesFolder = "Dependencies";
    private const string LegacyPatchesFolder = "NetStandardPatches";
    private const string BleedingEdgePatchesFolder = "MonoBleedingEdgePatches";

    private const string DebuggerOptionPrefix = "--debugger-agent=";

    /// <summary>dnSpy's Unity debugging puts the complete agent option in this variable.</summary>
    private const string DnSpyVariable = "DNSPY_UNITY_DBG2";

    private static MonoApi? s_api;
    private static nint s_domain;
    private static nint s_resolveMethod;

    private static int s_initialised;
    private static bool s_legacyRuntime;
    private static bool s_debuggerConfigured;
    private static bool s_debugInfoRequested;
    private static bool s_searchHookInstalled;
    private static string[] s_imageOverrideFolders = [];

    /// <summary>The root domain, once the player has created it.</summary>
    public static nint Domain => s_domain;

    /// <summary>Handle of the Mono library the game loaded, or zero when it is not a Mono game.</summary>
    public static nint Module => s_api?.Module ?? 0;

    /// <summary>The replacement for a Mono export, or zero for exports Kiln does not intercept.</summary>
    public static nint DetourFor(string symbol) => symbol switch
    {
        "mono_jit_init_version" => (nint)(delegate* unmanaged[Cdecl]<byte*, byte*, nint>)&OnJitInitVersion,
        "mono_jit_parse_options" => (nint)(delegate* unmanaged[Cdecl]<int, byte**, void>)&OnJitParseOptions,
        "mono_debug_init" => (nint)(delegate* unmanaged[Cdecl]<int, void>)&OnDebugInit,
        "mono_image_open_from_data_with_name" => (nint)(delegate* unmanaged[Cdecl]<byte*, uint, int, int*, int, byte*, nint>)&OnImageOpenFromData,
        _ => 0,
    };

    public static bool Bind(nint module)
    {
        s_api = MonoApi.Bind(module, out string? missing);
        if (s_api != null)
            return true;

        Log.Error($"The game's Mono runtime does not export {missing}. Kiln cannot load into it and the game will start without mods.");
        return false;
    }

    // ---- detours ---------------------------------------------------------------------------

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnJitInitVersion(byte* domainName, byte* runtimeVersion)
    {
        MonoApi api = s_api!;
        if (Interlocked.Exchange(ref s_initialised, 1) != 0)
            return api.JitInitVersion(domainName, runtimeVersion);

        StandardStreams.RevealToRuntime();

        try
        {
            PrepareRuntime(api, NativeText.FromUtf8(domainName), NativeText.FromUtf8(runtimeVersion));
        }
        catch (Exception problem)
        {
            Log.Error($"Preparing the Mono runtime failed: {problem}");
        }

        s_domain = api.JitInitVersion(domainName, runtimeVersion);
        if (s_domain == 0)
        {
            Log.Error("Mono did not create a domain; the managed core cannot be loaded.");
            return 0;
        }

        try
        {
            FinishRuntime(api);
            LoadManagedCore(api);
        }
        catch (Exception problem)
        {
            Log.Error($"Loading the managed core failed: {problem}");
        }

        return s_domain;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnJitParseOptions(int count, byte** options)
    {
        MonoApi api = s_api!;

        if (s_initialised == 0 && !s_debuggerConfigured && KilnConfig.Active.Loader.Debug)
        {
            // A game that asks for the debugger itself keeps its own settings.
            for (int i = 0; i < count; i++)
            {
                if (NativeText.SpanOf(options[i]).StartsWith("--debugger-agent"u8))
                    s_debuggerConfigured = true;
            }

            if (!s_debuggerConfigured)
            {
                PassOptionsWithDebugger(api, count, options);
                return;
            }
        }

        api.JitParseOptions(count, options);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDebugInit(int format)
    {
        s_debugInfoRequested = true;
        s_api!.DebugInit(format);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnImageOpenFromData(byte* data, uint length, int needCopy, int* status, int referenceOnly, byte* name)
    {
        MonoApi api = s_api!;

        try
        {
            string? replacement = FindImageOverride(NativeText.FromUtf8(name));
            if (replacement != null)
            {
                byte[] bytes = File.ReadAllBytes(replacement);
                if (bytes.Length != 0)
                {
                    Log.Detail($"Loading '{replacement}' in place of the game's '{NativeText.FromUtf8(name)}'.");

                    using var path = new Utf8Text(replacement);
                    fixed (byte* start = bytes)
                    {
                        // The array is only pinned for this call, so Mono has to take its own copy.
                        return api.ImageOpenFromDataWithName(start, (uint)bytes.Length, 1, status, referenceOnly, path.Pointer);
                    }
                }
            }
        }
        catch (Exception problem)
        {
            Log.Warning($"A library override could not be applied; the game's own copy is used: {problem.Message}");
        }

        return api.ImageOpenFromDataWithName(data, length, needCopy, status, referenceOnly, name);
    }

    // ---- runtime set-up --------------------------------------------------------------------

    /// <summary>Everything that has to happen before Mono creates the root domain.</summary>
    private static void PrepareRuntime(MonoApi api, string? domainName, string? runtimeVersion)
    {
        KilnConfig config = KilnConfig.Active;
        Log.Detail($"Mono is starting domain '{domainName}' for runtime {runtimeVersion}.");

        // "v2.0.50727" and the like mean the old Mono; the current one reports v4.
        s_legacyRuntime = runtimeVersion is ['v', >= '0' and < '4', ..];

        var searchFolders = new List<string>();
        foreach (string folder in config.Unity.MonoSearchPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            searchFolders.Add(Path.GetFullPath(folder, config.BaseDirectory));
        s_imageOverrideFolders = [.. searchFolders];

        string dependencies = Path.Combine(config.BaseDirectory, Bridge.HomeFolder, DependenciesFolder);
        if (s_legacyRuntime)
            searchFolders.Add(Path.Combine(dependencies, LegacyPatchesFolder));
        else if (config.Unity.BleedingEdgePatches)
            searchFolders.Add(Path.Combine(dependencies, BleedingEdgePatchesFolder));

        if (searchFolders.Count != 0)
        {
            // Setting the path replaces whatever was there, so the runtime's own folder goes last.
            string? ownFolder = NativeText.FromUtf8(api.AssemblyGetRootDir());
            if (!string.IsNullOrEmpty(ownFolder))
                searchFolders.Add(ownFolder);

            string searchPath = string.Join(Path.PathSeparator, searchFolders);
            Log.Detail($"Mono assembly search path: {searchPath}");

            using var text = new Utf8Text(searchPath);
            api.SetAssembliesPath(text.Pointer);
        }

        if (!config.Loader.Debug)
            return;

        if (!s_debuggerConfigured)
            PassOptionsWithDebugger(api, 0, null);

        bool debugInfoOn = s_debugInfoRequested || (api.DebugEnabled != null && api.DebugEnabled() != 0);
        if (!debugInfoOn)
        {
            Log.Detail("Switching on Mono debug information.");
            api.DebugInit(MonoApi.DebugFormatMono);
        }
    }

    /// <summary>Forwards the player's JIT options with the debugger agent option added to them.</summary>
    private static void PassOptionsWithDebugger(MonoApi api, int count, byte** options)
    {
        KilnConfig.MonoDebuggerSection debugger = KilnConfig.Active.MonoDebugger;

        string? option = Environment.GetEnvironmentVariable(DnSpyVariable);
        if (string.IsNullOrEmpty(option))
        {
            option = $"{DebuggerOptionPrefix}transport=dt_socket,server=y,address={debugger.Address}:{debugger.Port}";
            if (!debugger.Suspend)
                option += s_legacyRuntime ? ",suspend=n,defer=y" : ",suspend=n";
        }

        Log.Detail($"Mono JIT option added: {option}");

        // Mono keeps pointers into the options it is given, so this memory is never released.
        byte** extended = (byte**)NativeMemory.Alloc((nuint)(count + 1), (nuint)sizeof(byte*));
        for (int i = 0; i < count; i++)
            extended[i] = options[i];
        extended[count] = (byte*)Marshal.StringToCoTaskMemUTF8(option);

        s_debuggerConfigured = true;
        api.JitParseOptions(count + 1, extended);
    }

    /// <summary>What the player would do after creating the domain, done early because managed code is about to run.</summary>
    private static void FinishRuntime(MonoApi api)
    {
        api.ThreadSetMain(api.ThreadCurrent());

        if (!s_legacyRuntime && api.DomainSetConfig != null)
        {
            using var baseDirectory = new Utf8Text(GameInfo.GameDirectory);
            using var configFile = new Utf8Text(GameInfo.ExecutablePath + ".config");
            api.DomainSetConfig(s_domain, baseDirectory.Pointer, configFile.Pointer);
        }

        api.ConfigParse(null);
    }

    private static string? FindImageOverride(string? imageName)
    {
        if (string.IsNullOrEmpty(imageName) || s_imageOverrideFolders.Length == 0)
            return null;

        string fileName = Path.GetFileName(imageName);
        foreach (string folder in s_imageOverrideFolders)
        {
            string candidate = Path.Combine(folder, fileName);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    // ---- managed core ----------------------------------------------------------------------

    private static void LoadManagedCore(MonoApi api)
    {
        string corePath = Path.Combine(KilnConfig.Active.BaseDirectory, Bridge.HomeFolder, Bridge.MonoFolder, Bridge.CoreAssembly + ".dll");
        if (!File.Exists(corePath))
        {
            Log.Error($"The managed core was not found at '{corePath}'. Kiln is not active; reinstall it to restore the file.");
            return;
        }

        Log.Detail($"Loading '{corePath}' into the game's domain.");

        nint assembly;
        using (var path = new Utf8Text(corePath))
            assembly = api.DomainAssemblyOpen(s_domain, path.Pointer);
        if (assembly == 0)
        {
            Log.Error($"Mono refused to load '{corePath}'. The file may be damaged or built for a different runtime.");
            return;
        }

        nint entryType;
        using (var typeNamespace = new Utf8Text(Bridge.EntryNamespace))
        using (var typeName = new Utf8Text(Bridge.EntryType))
            entryType = api.ClassFromName(api.AssemblyGetImage(assembly), typeNamespace.Pointer, typeName.Pointer);
        if (entryType == 0)
        {
            Log.Error($"'{corePath}' does not contain {Bridge.EntryNamespace}.{Bridge.EntryType}; it does not match this bootstrap.");
            return;
        }

        nint attach = FindMethod(api, entryType, Bridge.EntryAttach, 1);
        s_resolveMethod = FindMethod(api, entryType, Bridge.EntryResolve, Bridge.EntryResolveArity);
        if (attach == 0 || s_resolveMethod == 0)
        {
            Log.Error($"{Bridge.EntryType} in '{corePath}' lacks {(attach == 0 ? Bridge.EntryAttach : Bridge.EntryResolve)}; it does not match this bootstrap.");
            return;
        }

        Log.Detail("Handing over to the managed core.");

        // A value-type argument is passed as a pointer to the value.
        nint bootstrap = GameInfo.BootstrapHandle;
        void** arguments = stackalloc void*[1];
        arguments[0] = &bootstrap;

        nint exception = 0;
        nint failure = api.RuntimeInvoke(attach, 0, arguments, &exception);

        if (exception != 0)
            Log.Error($"The managed core threw while starting: {api.Describe(exception) ?? "(the exception could not be described)"}");
        else if (failure != 0)
            Log.Error($"The managed core could not start: {api.ReadString(failure)}");
    }

    private static nint FindMethod(MonoApi api, nint type, string name, int parameterCount)
    {
        using var text = new Utf8Text(name);
        return api.ClassGetMethodFromName(type, text.Pointer, parameterCount);
    }

    /// <summary>
    /// Lets the managed core answer Mono's "where is this assembly?" questions. Meant to be called
    /// by the core from inside its Attach; before that there is no resolver to forward to.
    /// </summary>
    public static void InstallAssemblyResolver()
    {
        MonoApi? api = s_api;
        if (api == null || s_resolveMethod == 0)
        {
            Log.Warning("The assembly resolver was requested before the managed core had been loaded; the request was ignored.");
            return;
        }

        if (s_searchHookInstalled)
            return;

        s_searchHookInstalled = true;
        api.InstallAssemblySearchHook(&OnAssemblySearch, 0);
        Log.Detail("Mono assembly look-ups now go through the managed core.");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnAssemblySearch(MonoAssemblyName* name, nint userData)
    {
        MonoApi api = s_api!;

        void** arguments = stackalloc void*[Bridge.EntryResolveArity];
        arguments[0] = (void*)api.StringNew(s_domain, name->Name);
        arguments[1] = &name->Major;
        arguments[2] = &name->Minor;
        arguments[3] = &name->Build;
        arguments[4] = &name->Revision;

        nint exception = 0;
        var result = (MonoReflectionAssembly*)api.RuntimeInvoke(s_resolveMethod, 0, arguments, &exception);
        return exception != 0 || result == null ? 0 : result->Assembly;
    }
}
