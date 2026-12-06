using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Kiln.Native;

/// <summary>A native library loaded into the process, addressed the same way on every operating system.</summary>
public sealed class NativeModule
{
    public IntPtr Handle { get; }

    public NativeModule(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            throw new ArgumentException("A native module needs a non-null handle.", nameof(handle));
        Handle = handle;
    }

    /// <summary>Loads a library by path or name. Throws when the system loader refuses it.</summary>
    public static NativeModule Load(string path)
    {
        if (!TryLoad(path, out var module))
            throw new DllNotFoundException("Could not load native library '" + path + "'.");
        return module;
    }

    public static bool TryLoad(string path, out NativeModule module)
    {
        module = null;
        if (string.IsNullOrEmpty(path))
            return false;

        var handle = Open(path);
        if (handle == IntPtr.Zero)
            return false;

        module = new NativeModule(handle);
        return true;
    }

    /// <summary>Address of an exported symbol, or <see cref="IntPtr.Zero"/> when the library has no such export.</summary>
    public IntPtr FindExport(string name)
        => string.IsNullOrEmpty(name) ? IntPtr.Zero : Symbol(Handle, name);

    /// <summary>Address of an exported symbol. Throws when it is missing.</summary>
    public IntPtr GetExport(string name)
    {
        var address = FindExport(name);
        if (address == IntPtr.Zero)
            throw new EntryPointNotFoundException("Native export '" + name + "' was not found.");
        return address;
    }

    /// <summary>Binds an exported function to a delegate type.</summary>
    public T GetFunction<T>(string name) where T : class
        => (T)(object)Marshal.GetDelegateForFunctionPointer(GetExport(name), typeof(T));

    public bool TryGetFunction<T>(string name, out T function) where T : class
    {
        var address = FindExport(name);
        function = address == IntPtr.Zero
            ? null
            : (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        return function != null;
    }

#if WINDOWS
    private static IntPtr Open(string path) => LoadLibraryW(path);
    private static IntPtr Symbol(IntPtr handle, string name) => GetProcAddress(handle, name);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryW(string path);

    [DllImport("kernel32", CharSet = CharSet.Ansi, BestFitMapping = false)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);
#else
    private const int RtldNow = 2;

#if OSX
    private const string DlLibrary = "libSystem.B.dylib";
    private const string DefaultExtension = ".dylib";
#else
    private const string DlLibrary = "libdl.so.2";
    private const string DefaultExtension = ".so";
#endif

    private static IntPtr Open(string path)
        => dlopen(Path.HasExtension(path) ? path : path + DefaultExtension, RtldNow);

    private static IntPtr Symbol(IntPtr handle, string name) => dlsym(handle, name);

    [DllImport(DlLibrary)]
    private static extern IntPtr dlopen(string path, int flags);

    [DllImport(DlLibrary)]
    private static extern IntPtr dlsym(IntPtr handle, string name);
#endif
}
