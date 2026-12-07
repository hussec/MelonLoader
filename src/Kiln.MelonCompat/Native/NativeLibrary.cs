using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Kiln;
using Kiln.Native;

namespace MelonLoader;

/// <summary>A loaded native library. Loading and symbol lookup go through <c>Kiln.Native.NativeModule</c>.</summary>
public class NativeLibrary
{
    public readonly IntPtr Ptr;

    public NativeLibrary(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero)
            throw new ArgumentNullException(nameof(ptr));
        Ptr = ptr;
    }

    public static NativeLibrary Load(string filepath) => new NativeLibrary(LoadLib(filepath));
    public static NativeLibrary<T> Load<T>(string filepath) => new NativeLibrary<T>(LoadLib(filepath));
    public static T ReflectiveLoad<T>(string filepath) => Load<T>(filepath).Instance;

    public static IntPtr LoadLib(string filepath)
    {
        if (string.IsNullOrEmpty(filepath))
            throw new ArgumentNullException(nameof(filepath));

        IntPtr handle = AgnosticLoadLibrary(filepath);
        if (handle == IntPtr.Zero)
            throw new Exception("Unable to Load Native Library " + filepath + "!");
        return handle;
    }

    public IntPtr GetExport(string name) => GetExport(Ptr, name);
    public Delegate GetExport(Type type, string name) => GetExport(name).GetDelegate(type);
    public T GetExport<T>(string name) where T : Delegate => GetExport(name).GetDelegate<T>();
    public void GetExport<T>(string name, out T output) where T : Delegate => output = GetExport<T>(name);

    public static IntPtr GetExport(IntPtr nativeLib, string name)
    {
        if (nativeLib == IntPtr.Zero)
            throw new ArgumentNullException(nameof(nativeLib));
        if (string.IsNullOrEmpty(name))
            throw new ArgumentNullException(nameof(name));

        IntPtr address = AgnosticGetProcAddress(nativeLib, name);
        if (address == IntPtr.Zero)
            throw new Exception("Unable to Find Native Library Export " + name + "!");
        return address;
    }

    /// <summary>
    /// Loads a library by name or path; zero when the system refuses. Away from Windows a name
    /// without an extension is given the platform's (.so or .dylib) first.
    /// </summary>
    public static IntPtr AgnosticLoadLibrary(string name)
    {
        if (!Platform.IsWindows && !Path.HasExtension(name))
            name += Platform.IsMacOS ? ".dylib" : ".so";

        return NativeModule.TryLoad(name, out NativeModule module) ? module.Handle : IntPtr.Zero;
    }

    /// <summary>The address of an export, or zero when the library has none by that name.</summary>
    public static IntPtr AgnosticGetProcAddress(IntPtr hModule, string lpProcName)
        => hModule == IntPtr.Zero ? IntPtr.Zero : new NativeModule(hModule).FindExport(lpProcName);

    /// <summary>
    /// The POSIX call under its own name, for subclasses written against MelonLoader, where this was a
    /// P/Invoke. Here it is an ordinary method: <paramref name="flags"/> is ignored and the library is
    /// loaded the way Kiln loads any other.
    /// </summary>
    protected static IntPtr dlopen(string filename, int flags)
        => NativeModule.TryLoad(filename, out NativeModule module) ? module.Handle : IntPtr.Zero;

    /// <summary>The POSIX call under its own name; see <see cref="dlopen"/>.</summary>
    protected static IntPtr dlsym(IntPtr handle, string symbol) => AgnosticGetProcAddress(handle, symbol);
}

/// <summary>
/// A native library seen through <typeparamref name="T"/>: a class whose delegate-typed fields and
/// properties are named after the library's exports.
/// </summary>
public class NativeLibrary<T> : NativeLibrary
{
    public readonly T Instance;

    public NativeLibrary(IntPtr ptr) : base(ptr)
    {
        Type shape = typeof(T);
        if (shape.IsAbstract && shape.IsSealed)
            throw new Exception(shape.FullName + " is a static class and cannot be instantiated.");

        Instance = (T)Activator.CreateInstance(shape);
        const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        // Only delegates meant for native calls are bound; anything else on the class is its own business.
        // Compiler-generated fields are the storage behind auto-properties, which are bound below
        // under the property's own name.
        foreach (FieldInfo field in shape.GetFields(members))
            if (IsNativeDelegate(field.FieldType)
                && field.GetCustomAttributes(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false).Length == 0)
                field.SetValue(Instance, GetExport(field.FieldType, field.Name));

        foreach (PropertyInfo property in shape.GetProperties(members))
            if (property.CanWrite && property.GetIndexParameters().Length == 0 && IsNativeDelegate(property.PropertyType))
                property.SetValue(Instance, GetExport(property.PropertyType, property.Name), null);
    }

    private static bool IsNativeDelegate(Type type)
        => typeof(Delegate).IsAssignableFrom(type)
        && type.GetCustomAttributes(typeof(UnmanagedFunctionPointerAttribute), false).Length != 0;
}
