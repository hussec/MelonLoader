namespace Kiln.Bootstrap.Native;

/// <summary>Looks exported symbols up in a loaded module, whatever the platform calls that.</summary>
internal static unsafe class Symbols
{
    public static nint Find(nint module, string name)
    {
        if (module == 0)
            return 0;

#if WINDOWS
        return Win32.GetProcAddress(module, name);
#elif OSX
        using var text = new Utf8Text(name);
        return MacShim.RealDlSym(module, text.Pointer);
#else
        return Libc.DlSym(module, name);
#endif
    }
}
