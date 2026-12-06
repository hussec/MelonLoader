using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Runtime.CoreClr;

/// <summary>
/// The .NET hosting API (hostfxr and nethost). Paths and names are UTF-16 on Windows and UTF-8
/// everywhere else, hence the <see cref="HostText"/> helper.
/// </summary>
internal sealed unsafe partial class HostFxr
{
    /// <summary>hdt_load_assembly_and_get_function_pointer</summary>
    private const int LoadAssemblyAndGetFunctionPointer = 5;

    /// <summary>UNMANAGEDCALLERSONLY_METHOD: the method is marked for native callers and needs no delegate type.</summary>
    private static readonly nint UnmanagedCallersOnlyMethod = -1;

    [StructLayout(LayoutKind.Sequential)]
    private struct InitialiseParameters
    {
        public nuint Size;
        public nint HostPath;
        public nint DotnetRoot;
    }

    private readonly delegate* unmanaged[Cdecl]<nint, InitialiseParameters*, nint*, int> _initialiseForRuntimeConfig;
    private readonly delegate* unmanaged[Cdecl]<nint, int, nint*, int> _getRuntimeDelegate;
    private readonly delegate* unmanaged[Cdecl]<nint, int> _close;
    private readonly delegate* unmanaged[Cdecl]<delegate* unmanaged[Cdecl]<nint, void>, nint> _setErrorWriter;

    private HostFxr(nint library)
    {
        _initialiseForRuntimeConfig = (delegate* unmanaged[Cdecl]<nint, InitialiseParameters*, nint*, int>)Symbols.Find(library, "hostfxr_initialize_for_runtime_config");
        _getRuntimeDelegate = (delegate* unmanaged[Cdecl]<nint, int, nint*, int>)Symbols.Find(library, "hostfxr_get_runtime_delegate");
        _close = (delegate* unmanaged[Cdecl]<nint, int>)Symbols.Find(library, "hostfxr_close");
        _setErrorWriter = (delegate* unmanaged[Cdecl]<delegate* unmanaged[Cdecl]<nint, void>, nint>)Symbols.Find(library, "hostfxr_set_error_writer");
    }

    public static HostFxr? Load(string path)
    {
        if (!NativeLibrary.TryLoad(path, out nint library))
            return null;

        var host = new HostFxr(library);
        return host._initialiseForRuntimeConfig != null && host._getRuntimeDelegate != null && host._close != null ? host : null;
    }

    /// <summary>
    /// Sends the host's own diagnostics to <paramref name="writer"/> instead of standard error.
    /// Passing null restores the default. The text arrives in the platform's host encoding.
    /// </summary>
    public void SetErrorWriter(delegate* unmanaged[Cdecl]<nint, void> writer)
    {
        if (_setErrorWriter != null)
            _setErrorWriter(writer);
    }

    /// <summary>
    /// Works out which runtime the configuration file calls for. Nothing is loaded yet, so a
    /// failure here leaves the process free to try a different installation.
    /// </summary>
    /// <returns>The host's status code; negative values are failures.</returns>
    public int Initialise(string runtimeConfigPath, string? dotnetRoot, out nint context)
    {
        nint config = HostText.Allocate(runtimeConfigPath);
        nint root = dotnetRoot == null ? 0 : HostText.Allocate(dotnetRoot);
        try
        {
            var parameters = new InitialiseParameters { Size = (nuint)sizeof(InitialiseParameters), DotnetRoot = root };
            nint handle = 0;
            int status = _initialiseForRuntimeConfig(config, root == 0 ? null : &parameters, &handle);
            context = handle;
            return status;
        }
        finally
        {
            HostText.Free(config);
            HostText.Free(root);
        }
    }

    /// <summary>
    /// Starts the runtime and resolves an <c>[UnmanagedCallersOnly]</c> method in the given assembly.
    /// </summary>
    /// <returns>The method's address, or zero with <paramref name="status"/> holding the host's error.</returns>
    public nint LoadEntryPoint(nint context, string assemblyPath, string typeName, string methodName, out int status)
    {
        nint loader = 0;
        status = _getRuntimeDelegate(context, LoadAssemblyAndGetFunctionPointer, &loader);
        if (status < 0 || loader == 0)
            return 0;

        // CORECLR_DELEGATE_CALLTYPE is stdcall on 32-bit Windows and the default convention elsewhere.
        var load = (delegate* unmanaged[Stdcall]<nint, nint, nint, nint, nint, nint*, int>)loader;

        nint assembly = HostText.Allocate(assemblyPath);
        nint type = HostText.Allocate(typeName);
        nint method = HostText.Allocate(methodName);
        try
        {
            nint entryPoint = 0;
            status = load(assembly, type, method, UnmanagedCallersOnlyMethod, 0, &entryPoint);
            return status < 0 ? 0 : entryPoint;
        }
        finally
        {
            HostText.Free(assembly);
            HostText.Free(type);
            HostText.Free(method);
        }
    }

    public void Close(nint context)
    {
        if (context != 0)
            _close(context);
    }

    // ---- nethost: finding an installed runtime ------------------------------------------------

    [LibraryImport("nethost", EntryPoint = "get_hostfxr_path")]
    private static partial int GetHostFxrPath(void* buffer, nuint* size, nint parameters);

    /// <summary>Asks nethost where the machine-wide (or DOTNET_ROOT) installation keeps hostfxr.</summary>
    public static string? FindInstalled()
    {
        const int Capacity = 2048;
        void* buffer = NativeMemory.Alloc(Capacity, (nuint)sizeof(char));
        try
        {
            nuint size = Capacity;
            return GetHostFxrPath(buffer, &size, 0) == 0 ? HostText.Read((nint)buffer) : null;
        }
        finally
        {
            NativeMemory.Free(buffer);
        }
    }
}

/// <summary>Strings in the hosting API's <c>char_t</c>.</summary>
internal static class HostText
{
#if WINDOWS
    public static nint Allocate(string text) => Marshal.StringToCoTaskMemUni(text);
    public static string? Read(nint text) => Marshal.PtrToStringUni(text);
#else
    public static nint Allocate(string text) => Marshal.StringToCoTaskMemUTF8(text);
    public static string? Read(nint text) => Marshal.PtrToStringUTF8(text);
#endif

    public static void Free(nint text) => Marshal.FreeCoTaskMem(text);
}
