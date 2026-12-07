using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using HarmonyLib;
using Kiln;
using Kiln.Game;
using Kiln.MelonCompat;
using Kiln.Native;
using MelonLoader.InternalUtils;
using MelonLoader.Utils;
using MonoMod.Utils;
using Platform = Kiln.Platform;

namespace MelonLoader;

/// <summary>
/// MelonLoader's grab-bag of helpers. Environment questions are answered by Kiln; the rest are small
/// conveniences that mods call directly and are implemented here.
/// </summary>
public static class MelonUtils
{
    // ---- where are we --------------------------------------------------------------------------

    public static MelonPlatformAttribute.CompatiblePlatforms CurrentPlatform
    {
        get
        {
            if (Platform.IsLinux)
                return MelonPlatformAttribute.CompatiblePlatforms.LINUX;
            if (Platform.IsMacOS)
                return MelonPlatformAttribute.CompatiblePlatforms.MAC;
            return Platform.Is64Bit ? MelonPlatformAttribute.CompatiblePlatforms.WINDOWS_X64 : MelonPlatformAttribute.CompatiblePlatforms.WINDOWS_X86;
        }
    }

    public static MelonPlatformDomainAttribute.CompatibleDomains CurrentDomain
        => Platform.IsIl2Cpp ? MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP : MelonPlatformDomainAttribute.CompatibleDomains.MONO;

    /// <summary>The running game as a [MelonGame], for comparing against a mod's own.</summary>
    public static MelonGameAttribute CurrentGameAttribute => new MelonGameAttribute(GameInfo.Developer, GameInfo.Name);

    private static string _hashCode;

    /// <summary>
    /// The hash of this assembly's file, which is what [VerifyLoaderBuild] is compared with. It is the
    /// hash of Kiln's compatibility layer and so never equals the hash of a MelonLoader build.
    /// </summary>
    public static string HashCode => _hashCode ??= ComputeSimpleSHA256Hash(typeof(MelonUtils).Assembly.Location) ?? "";

    public static bool IsGame32Bit() => !Platform.Is64Bit;
    public static bool IsGameIl2Cpp() => Platform.IsIl2Cpp;
    public static bool IsOldMono() => Platform.IsLegacyMono;
    public static bool IsUnderWineOrSteamProton() => Platform.IsWine;

    public static PlatformID GetPlatform
        => Platform.IsWindows ? PlatformID.Win32NT : Platform.IsMacOS ? PlatformID.MacOSX : PlatformID.Unix;

    public static bool IsUnix => Platform.IsLinux;
    public static bool IsWindows => Platform.IsWindows;
    public static bool IsMac => Platform.IsMacOS;

    // ---- small helpers ---------------------------------------------------------------------------

    public static T Clamp<T>(T value, T min, T max) where T : IComparable<T>
        => value.CompareTo(min) < 0 ? min : value.CompareTo(max) > 0 ? max : value;

    /// <summary>Walks <paramref name="parentLevel"/> folders up from <paramref name="path"/>, stopping at the root.</summary>
    public static string GetPathAncestor(string path, int parentLevel)
    {
        for (int i = 0; i < parentLevel; i++)
        {
            string parent = Path.GetDirectoryName(path);
            if (parent == null)
                break;
            path = parent;
        }
        return path;
    }

    /// <summary>
    /// Points the current directory, and on Mono the application base, at <paramref name="dirpath"/>.
    /// The application base cannot be changed on CoreCLR, where only the current directory moves.
    /// </summary>
    public static void SetCurrentDomainBaseDirectory(string dirpath, AppDomain domain = null)
    {
        if (Platform.IsMono)
        {
            try
            {
                var setup = typeof(AppDomain).GetProperty("SetupInformationNoCopy", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.GetValue(domain ?? AppDomain.CurrentDomain, null) as AppDomainSetup;
                setup?.SetApplicationBase(dirpath);
            }
            catch (Exception failure)
            {
                MelonLogger.Warning("Could not change the application base: " + failure.Message);
            }
        }

        Directory.SetCurrentDirectory(dirpath);
    }

    /// <summary>The melon whose code is calling, judged from the call stack, or null.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static MelonBase GetMelonFromStackTrace() => GetMelonFromStackTrace(new StackTrace(1, false), true);

    /// <summary>The first melon found in a stack trace: in its top three frames, or anywhere if <paramref name="allFrames"/>.</summary>
    public static MelonBase GetMelonFromStackTrace(StackTrace st, bool allFrames = false)
    {
        if (st == null)
            return null;

        int limit = allFrames ? st.FrameCount : Math.Min(3, st.FrameCount);
        for (int i = 0; i < limit; i++)
        {
            Assembly assembly;
            try { assembly = st.GetFrame(i)?.GetMethod()?.DeclaringType?.Assembly; }
            catch (Exception) { continue; } // some runtimes cannot describe every frame

            var owner = MelonAssembly.Find(assembly);
            if (owner == null)
                continue;

            foreach (var melon in owner.LoadedMelons)
                if (melon.Registered)
                    return melon;
        }

        return null;
    }

    /// <summary>The SHA-256 of a file as upper-case hex, or null if the file does not exist.</summary>
    public static string ComputeSimpleSHA256Hash(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            return null;

        using (var algorithm = SHA256.Create())
            return algorithm.ComputeHash(File.ReadAllBytes(filePath)).ToString("X2");
    }

    /// <summary>The SHA-512 of a file as upper-case hex, or null if the file does not exist.</summary>
    public static string ComputeSimpleSHA512Hash(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            return null;

        using (var algorithm = SHA512.Create())
            return algorithm.ComputeHash(File.ReadAllBytes(filePath)).ToString("X2");
    }

    // The four ToString extensions print every byte in turn with no separator.

    public static string ToString(this byte[] data) => Join(data, b => b.ToString());
    public static string ToString(this byte[] data, string format) => Join(data, b => b.ToString(format));
    public static string ToString(this byte[] data, IFormatProvider provider) => Join(data, b => b.ToString(provider));
    public static string ToString(this byte[] data, string format, IFormatProvider provider) => Join(data, b => b.ToString(format, provider));

    private static string Join(byte[] data, Func<byte, string> print)
    {
        var text = new StringBuilder(data.Length * 2);
        foreach (byte b in data)
            text.Append(print(b));
        return text.ToString();
    }

    /// <summary>Reads JSON into <typeparamref name="T"/> with Json.NET. Returns default, and logs, when it cannot.</summary>
    [Obsolete("Please use Newtonsoft.Json or System.Text.Json instead. This will be removed in a future version.", true)]
    public static T ParseJSONStringtoStruct<T>(string jsonstr)
    {
        if (string.IsNullOrEmpty(jsonstr))
            return default;

        try
        {
            return Newtonsoft.Json.JsonConvert.DeserializeObject<T>(jsonstr);
        }
        catch (Exception failure)
        {
            MelonLogger.Error("Could not read JSON as " + typeof(T).Name + ": " + failure);
            return default;
        }
    }

    public static T PullAttributeFromAssembly<T>(Assembly asm, bool inherit = false) where T : Attribute
    {
        T[] found = PullAttributesFromAssembly<T>(asm, inherit);
        return found == null || found.Length == 0 ? null : found[0];
    }

    /// <summary>
    /// The assembly's attributes of type <typeparamref name="T"/> or a type derived from it. Returns
    /// null, not an empty array, for an assembly without any attributes, as MelonLoader does.
    /// </summary>
    public static T[] PullAttributesFromAssembly<T>(Assembly asm, bool inherit = false) where T : Attribute
    {
        Attribute[] all = Attribute.GetCustomAttributes(asm, inherit);
        if (all == null || all.Length == 0)
            return null;

        var matches = new List<T>();
        foreach (Attribute attribute in all)
            if (attribute is T match)
                matches.Add(match);
        return matches.ToArray();
    }

    public static bool IsTypeEqualToName(Type type1, string type2)
        => type1 != null && (type1.Name == type2 || (type1 != typeof(object) && IsTypeEqualToName(type1.BaseType, type2)));

    public static bool IsTypeEqualToFullName(Type type1, string type2)
        => type1 != null && (type1.FullName == type2 || (type1 != typeof(object) && IsTypeEqualToFullName(type1.BaseType, type2)));

    public static string MakePlural(this string str, int amount) => amount == 1 ? str : str + "s";

    public static IEnumerable<Type> GetValidTypes(this Assembly asm) => GetValidTypes(asm, null);

    /// <summary>The types of an assembly that can be loaded, skipping those whose dependencies are missing.</summary>
    public static IEnumerable<Type> GetValidTypes(this Assembly asm, LemonFunc<Type, bool> predicate)
    {
        Type[] types;
        try
        {
            types = asm.GetTypes();
        }
        catch (ReflectionTypeLoadException partial)
        {
            types = partial.Types;
        }
        catch (Exception)
        {
            types = new Type[0];
        }

        var valid = new List<Type>();
        foreach (Type type in types)
            if (type != null && (predicate == null || predicate(type)))
                valid.Add(type);
        return valid;
    }

    public static Type GetValidType(this Assembly asm, string typeName) => GetValidType(asm, typeName, null);

    public static Type GetValidType(this Assembly asm, string typeName, LemonFunc<Type, bool> predicate)
    {
        Type type;
        try { type = asm.GetType(typeName); }
        catch (Exception) { return null; }

        return type != null && (predicate == null || predicate(type)) ? type : null;
    }

    /// <summary>True when the method's whole body is "throw new ...", the shape of a stripped or stub method.</summary>
    public static bool IsNotImplemented(this MethodBase methodBase)
    {
        if (methodBase == null)
            throw new ArgumentNullException(nameof(methodBase));

        using (var copy = new DynamicMethodDefinition(methodBase))
        {
            var instructions = copy.Definition.Body.Instructions;
            return instructions.Count == 2 && instructions[1].OpCode.Code == Mono.Cecil.Cil.Code.Throw;
        }
    }

    public static bool IsManagedDLL(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".dll", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            AssemblyName.GetAssemblyName(path);
            return true;
        }
        catch (FileLoadException)
        {
            // Already loaded from elsewhere: it is an assembly all the same.
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // ---- Harmony ---------------------------------------------------------------------------------
    // PatchAll that keeps going when one patch class fails, instead of abandoning the rest.

    public static void TryPatchAll(this HarmonyLib.Harmony harmony, Assembly assembly) => TryPatchAll(harmony, assembly, false);

    public static List<MethodInfo> TryPatchAll(this HarmonyLib.Harmony harmony, Assembly assembly, bool allowUnannotatedType)
    {
        var patched = new List<MethodInfo>();
        foreach (Type type in assembly.GetValidTypes())
        {
            var fromType = harmony.TryPatchAll(type, allowUnannotatedType);
            if (fromType != null)
                patched.AddRange(fromType);
        }
        return patched;
    }

    public static void TryPatchAll(this HarmonyLib.Harmony harmony, Type type) => TryPatchAll(harmony, type, true);

    public static List<MethodInfo> TryPatchAll(this HarmonyLib.Harmony harmony, Type type, bool allowUnannotatedType)
    {
        try
        {
            return harmony.CreateClassProcessor(type, allowUnannotatedType).Patch();
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static HarmonyMethod ToNewHarmonyMethod(this MethodInfo methodInfo)
        => new HarmonyMethod(methodInfo ?? throw new ArgumentNullException(nameof(methodInfo)));

    public static DynamicMethodDefinition ToNewDynamicMethodDefinition(this MethodBase methodBase)
        => new DynamicMethodDefinition(methodBase ?? throw new ArgumentNullException(nameof(methodBase)));

    // ---- runtime internals -----------------------------------------------------------------------

    /// <summary>Sets Mono's private application-base field. Does nothing on runtimes that have no such field.</summary>
    public static void SetApplicationBase(this AppDomainSetup _this, string value)
        => typeof(AppDomainSetup).GetField("application_base", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(_this, value);

    /// <summary>Sets the protected HashSizeValue field of a hash algorithm, for hand-written algorithms on old runtimes.</summary>
    public static void SetHashSizeValue(this HashAlgorithm _this, int value)
        => typeof(HashAlgorithm).GetField("HashSizeValue", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(_this, value);

    /// <summary>Like Path.HasExtension, but only rejects the characters no file system accepts.</summary>
    public static bool ContainsExtension(this string path)
    {
        if (path == null)
            return false;

        foreach (char c in path)
            if (c == '"' || c == '<' || c == '>' || c == '|' || c < 32)
                throw new ArgumentException("The path contains characters that are not allowed in a path.", nameof(path));

        for (int i = path.Length - 1; i >= 0; i--)
        {
            char c = path[i];
            if (c == '.')
                return i != path.Length - 1;
            if (c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar || c == Path.VolumeSeparatorChar)
                break;
        }
        return false;
    }

    // ---- native ----------------------------------------------------------------------------------

    public static void GetDelegate<T>(this IntPtr ptr, out T output) where T : Delegate => output = GetDelegate<T>(ptr);

    public static T GetDelegate<T>(this IntPtr ptr) where T : Delegate => GetDelegate(ptr, typeof(T)) as T;

    public static Delegate GetDelegate(this IntPtr ptr, Type type)
    {
        if (ptr == IntPtr.Zero)
            throw new ArgumentNullException(nameof(ptr));

        return Marshal.GetDelegateForFunctionPointer(ptr, type)
            ?? throw new Exception("Unable to get a delegate of type " + type.FullName + " for the function pointer.");
    }

    public static IntPtr GetFunctionPointer(this Delegate del) => Marshal.GetFunctionPointerForDelegate(del);

    public static NativeLibrary ToNewNativeLibrary(this IntPtr ptr) => new NativeLibrary(ptr);
    public static NativeLibrary<T> ToNewNativeLibrary<T>(this IntPtr ptr) => new NativeLibrary<T>(ptr);
    public static IntPtr GetNativeLibraryExport(this IntPtr ptr, string name) => NativeLibrary.GetExport(ptr, name);

    /// <summary>Loads the Unity class database that ships inside Kiln.dll into an AssetsTools manager.</summary>
    public static ClassPackageFile LoadIncludedClassPackage(this AssetsManager assetsManager)
    {
        var kiln = typeof(KilnInfo).Assembly;
        foreach (string name in kiln.GetManifestResourceNames())
        {
            if (name.IndexOf("classdata", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            using (var stream = kiln.GetManifestResourceStream(name))
                return assetsManager.LoadClassPackage(stream);
        }
        return null;
    }

    /// <summary>
    /// Asks Kiln to retitle the console window. Kiln only does so for a console it opened itself and
    /// when the user has not asked for the title to be left alone.
    /// </summary>
    public static void SetConsoleTitle(string title) => Kiln.Hosting.ConsoleTitle.Set(title);

    public static string GetFileProductName(string filepath) => FileVersionInfo.GetVersionInfo(filepath)?.ProductName;

    /// <summary>Adds a folder to the search path the operating system uses for native libraries loaded from now on.</summary>
    public static void AddNativeDLLDirectory(string path)
    {
        if (Platform.IsMacOS)
            return;

        path = Path.GetFullPath(path);
        if (!Directory.Exists(path))
            return;

        string variable = Platform.IsWindows ? "PATH" : "LD_LIBRARY_PATH";
        string current = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, string.IsNullOrEmpty(current) ? path : current + Path.PathSeparator + path);
    }

    #region Obsolete Members

    [Obsolete("Use MelonEnvironment.MelonBaseDirectory instead. This will be removed in a future update.", true)]
    public static string BaseDirectory => MelonEnvironment.MelonBaseDirectory;

    [Obsolete("Use MelonEnvironment.GameRootDirectory instead. This will be removed in a future update.", true)]
    public static string GameDirectory => MelonEnvironment.GameRootDirectory;

    [Obsolete("Use MelonEnvironment.MelonLoaderDirectory instead. This will be removed in a future update.", true)]
    public static string MelonLoaderDirectory => MelonEnvironment.MelonLoaderDirectory;

    [Obsolete("Use MelonEnvironment.UserDataDirectory instead. This will be removed in a future update.", true)]
    public static string UserDataDirectory => MelonEnvironment.UserDataDirectory;

    [Obsolete("Use MelonEnvironment.UserLibsDirectory instead. This will be removed in a future update.", true)]
    public static string UserLibsDirectory => MelonEnvironment.UserLibsDirectory;

    [Obsolete("MelonLoader.MelonUtils.GetUnityVersion() is obsolete. Please use MelonLoader.InternalUtils.UnityInformationHandler.EngineVersion instead. This will be removed in a future update.", true)]
    public static string GetUnityVersion() => UnityInformationHandler.EngineVersion.ToStringWithoutType();

    [Obsolete("MelonLoader.MelonUtils.GameDeveloper is obsolete. Please use MelonLoader.InternalUtils.UnityInformationHandler.GameDeveloper instead. This will be removed in a future update.", true)]
    public static string GameDeveloper => UnityInformationHandler.GameDeveloper;

    [Obsolete("MelonLoader.MelonUtils.GameName is obsolete. Please use MelonLoader.InternalUtils.UnityInformationHandler.GameName instead. This will be removed in a future update.", true)]
    public static string GameName => UnityInformationHandler.GameName;

    [Obsolete("MelonLoader.MelonUtils.GameVersion is obsolete. Please use MelonLoader.InternalUtils.UnityInformationHandler.GameVersion instead. This will be removed in a future update.", true)]
    public static string GameVersion => UnityInformationHandler.GameVersion;

    [Obsolete("Use MelonEnvironment.GameExecutablePath instead. This will be removed in a future update.", true)]
    public static string GetApplicationPath() => MelonEnvironment.GameExecutablePath;

    [Obsolete("Use MelonEnvironment.UnityGameDataDirectory instead. This will be removed in a future update.", true)]
    public static string GetGameDataDirectory() => MelonEnvironment.UnityGameDataDirectory;

    [Obsolete("Use MelonEnvironment.MelonManagedDirectory instead. This will be removed in a future update.", true)]
    public static string GetManagedDirectory() => MelonEnvironment.MelonManagedDirectory;

    /// <summary>
    /// The pre-0.6 hooking call. <paramref name="target"/> is the address of a variable holding the
    /// function to hook; on return that variable holds the trampoline for calling the original.
    /// </summary>
    [Obsolete("Use NativeUtils.NativeHook instead. This will be removed in a future update.", true)]
    public static void NativeHookAttach(IntPtr target, IntPtr detour) => LegacyHooks.Attach(target, detour);

    /// <summary>Undoes <see cref="NativeHookAttach"/>; <paramref name="target"/> is the same variable's address.</summary>
    [Obsolete("Use NativeUtils.NativeHook instead. This will be removed in a future update.", true)]
    public static void NativeHookDetach(IntPtr target, IntPtr detour) => LegacyHooks.Detach(target, detour);

    #endregion
}
