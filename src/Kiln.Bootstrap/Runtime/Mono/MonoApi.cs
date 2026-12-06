using System.Runtime.InteropServices;
using Kiln.Bootstrap.Native;

namespace Kiln.Bootstrap.Runtime.Mono;

/// <summary>
/// The part of Mono's embedding API that Kiln calls, bound to the runtime library the game loaded.
/// Signatures follow Mono's public headers; <c>mono_bool</c> is a 32-bit integer.
/// </summary>
internal sealed unsafe class MonoApi
{
    /// <summary>MONO_DEBUG_FORMAT_MONO</summary>
    public const int DebugFormatMono = 1;

    public nint Module { get; private init; }

    public delegate* unmanaged[Cdecl]<byte*, byte*, nint> JitInitVersion { get; private init; }
    public delegate* unmanaged[Cdecl]<int, byte**, void> JitParseOptions { get; private init; }
    public delegate* unmanaged[Cdecl]<int, void> DebugInit { get; private init; }
    public delegate* unmanaged[Cdecl]<byte*, uint, int, int*, int, byte*, nint> ImageOpenFromDataWithName { get; private init; }

    public delegate* unmanaged[Cdecl]<byte*, void> SetAssembliesPath { get; private init; }
    public delegate* unmanaged[Cdecl]<byte*> AssemblyGetRootDir { get; private init; }
    public delegate* unmanaged[Cdecl]<byte*, void> ConfigParse { get; private init; }
    public delegate* unmanaged[Cdecl]<nint> ThreadCurrent { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, void> ThreadSetMain { get; private init; }

    public delegate* unmanaged[Cdecl]<nint, byte*, nint> DomainAssemblyOpen { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, nint> AssemblyGetImage { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, byte*, byte*, nint> ClassFromName { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, byte*, int, nint> ClassGetMethodFromName { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, nint, void**, nint*, nint> RuntimeInvoke { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, nint> ObjectGetClass { get; private init; }

    public delegate* unmanaged[Cdecl]<nint, byte*, nint> StringNew { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, byte*> StringToUtf8 { get; private init; }
    public delegate* unmanaged[Cdecl]<void*, void> Free { get; private init; }

    public delegate* unmanaged[Cdecl]<delegate* unmanaged[Cdecl]<MonoAssemblyName*, nint, nint>, nint, void> InstallAssemblySearchHook { get; private init; }

    // Not present in every Mono that Unity has shipped.
    public delegate* unmanaged[Cdecl]<int> DebugEnabled { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, byte*, byte*, void> DomainSetConfig { get; private init; }
    public delegate* unmanaged[Cdecl]<nint, nint*, nint> ObjectToString { get; private init; }

    /// <summary>
    /// Resolves the API from <paramref name="module"/>. Returns null and names the first absent
    /// function when the library is not a Mono that Kiln can drive.
    /// </summary>
    public static MonoApi? Bind(nint module, out string? missing)
    {
        string? firstMissing = null;

        nint Required(string name)
        {
            nint address = Symbols.Find(module, name);
            if (address == 0)
                firstMissing ??= name;
            return address;
        }

        nint Optional(string name) => Symbols.Find(module, name);

        // Old Unity forks of Mono expose GLib's allocator instead of mono_free.
        nint free = Optional("mono_free");
        if (free == 0)
            free = Required("g_free");

        var api = new MonoApi
        {
            Module = module,

            JitInitVersion = (delegate* unmanaged[Cdecl]<byte*, byte*, nint>)Required("mono_jit_init_version"),
            JitParseOptions = (delegate* unmanaged[Cdecl]<int, byte**, void>)Required("mono_jit_parse_options"),
            DebugInit = (delegate* unmanaged[Cdecl]<int, void>)Required("mono_debug_init"),
            ImageOpenFromDataWithName = (delegate* unmanaged[Cdecl]<byte*, uint, int, int*, int, byte*, nint>)Required("mono_image_open_from_data_with_name"),

            SetAssembliesPath = (delegate* unmanaged[Cdecl]<byte*, void>)Required("mono_set_assemblies_path"),
            AssemblyGetRootDir = (delegate* unmanaged[Cdecl]<byte*>)Required("mono_assembly_getrootdir"),
            ConfigParse = (delegate* unmanaged[Cdecl]<byte*, void>)Required("mono_config_parse"),
            ThreadCurrent = (delegate* unmanaged[Cdecl]<nint>)Required("mono_thread_current"),
            ThreadSetMain = (delegate* unmanaged[Cdecl]<nint, void>)Required("mono_thread_set_main"),

            DomainAssemblyOpen = (delegate* unmanaged[Cdecl]<nint, byte*, nint>)Required("mono_domain_assembly_open"),
            AssemblyGetImage = (delegate* unmanaged[Cdecl]<nint, nint>)Required("mono_assembly_get_image"),
            ClassFromName = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, nint>)Required("mono_class_from_name"),
            ClassGetMethodFromName = (delegate* unmanaged[Cdecl]<nint, byte*, int, nint>)Required("mono_class_get_method_from_name"),
            RuntimeInvoke = (delegate* unmanaged[Cdecl]<nint, nint, void**, nint*, nint>)Required("mono_runtime_invoke"),
            ObjectGetClass = (delegate* unmanaged[Cdecl]<nint, nint>)Required("mono_object_get_class"),

            StringNew = (delegate* unmanaged[Cdecl]<nint, byte*, nint>)Required("mono_string_new"),
            StringToUtf8 = (delegate* unmanaged[Cdecl]<nint, byte*>)Required("mono_string_to_utf8"),
            Free = (delegate* unmanaged[Cdecl]<void*, void>)free,

            InstallAssemblySearchHook = (delegate* unmanaged[Cdecl]<delegate* unmanaged[Cdecl]<MonoAssemblyName*, nint, nint>, nint, void>)Required("mono_install_assembly_search_hook"),

            DebugEnabled = (delegate* unmanaged[Cdecl]<int>)Optional("mono_debug_enabled"),
            DomainSetConfig = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, void>)Optional("mono_domain_set_config"),
            ObjectToString = (delegate* unmanaged[Cdecl]<nint, nint*, nint>)Optional("mono_object_to_string"),
        };

        missing = firstMissing;
        return firstMissing == null ? api : null;
    }

    /// <summary>Copies a MonoString into a managed string.</summary>
    public string? ReadString(nint monoString)
    {
        if (monoString == 0)
            return null;

        byte* utf8 = StringToUtf8(monoString);
        if (utf8 == null)
            return null;

        string? text = NativeText.FromUtf8(utf8);
        Free(utf8);
        return text;
    }

    /// <summary>The result of calling ToString on a managed object, typically an exception.</summary>
    public string? Describe(nint managedObject)
    {
        if (managedObject == 0)
            return null;

        nint failure = 0;
        nint text;

        if (ObjectToString != null)
        {
            text = ObjectToString(managedObject, &failure);
        }
        else
        {
            using var methodName = new Utf8Text("ToString");
            nint method = ClassGetMethodFromName(ObjectGetClass(managedObject), methodName.Pointer, 0);
            if (method == 0)
                return null;
            text = RuntimeInvoke(method, managedObject, null, &failure);
        }

        return failure == 0 ? ReadString(text) : null;
    }
}

/// <summary>MonoAssemblyName, as the assembly search hook receives it.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MonoAssemblyName
{
    public byte* Name;
    public byte* Culture;
    public byte* HashValue;
    public byte* PublicKey;
    public fixed byte PublicKeyToken[17];
    public uint HashAlgorithm;
    public uint HashLength;
    public uint Flags;
    public ushort Major;
    public ushort Minor;
    public ushort Build;
    public ushort Revision;
    public uint Architecture;
}

/// <summary>The head of a MonoReflectionAssembly: an object header, then the assembly it wraps.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MonoReflectionAssembly
{
    public nint VTable;
    public nint Synchronisation;
    public nint Assembly;
}
