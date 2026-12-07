using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using Kiln.MelonCompat;
using Semver;

namespace MelonLoader;

/// <summary>
/// An assembly that contains melons, together with the melons found in it.
/// </summary>
/// <remarks>
/// Kiln keeps its own record of addon assemblies (<c>AddonAssembly</c>). This class exists because the
/// MelonLoader API exposes it; it holds the MelonLoader-shaped view of the same assembly.
/// </remarks>
public sealed class MelonAssembly
{
    #region Static

    private static readonly List<MelonAssembly> Known = new List<MelonAssembly>();

    /// <summary>Raised when an assembly is about to be searched for melons.</summary>
    public static readonly MelonEvent<Assembly> OnAssemblyResolving = new MelonEvent<Assembly>();

    /// <summary>Lets a mod supply melons for assemblies that do not declare them with [MelonInfo].</summary>
    public static event LemonFunc<Assembly, ResolvedMelons> CustomMelonResolvers;

    internal static bool HasCustomResolvers => CustomMelonResolvers != null;

    public static ReadOnlyCollection<MelonAssembly> LoadedAssemblies
    {
        get
        {
            lock (Known)
                return new List<MelonAssembly>(Known).AsReadOnly();
        }
    }

    /// <summary>The loaded melon of type <typeparamref name="T"/>, or null.</summary>
    public static T FindMelonInstance<T>() where T : MelonBase
    {
        foreach (var assembly in LoadedAssemblies)
            foreach (var melon in assembly.LoadedMelons)
                if (melon is T match)
                    return match;

        return null;
    }

    /// <summary>The melon assembly that <paramref name="member"/> belongs to, or null if it is not part of one.</summary>
    public static MelonAssembly GetMelonAssemblyOfMember(MemberInfo member, object obj = null)
    {
        if (member == null)
            return null;
        if (obj is MelonBase melon)
            return melon.MelonAssembly;

        return Find(member.DeclaringType?.Assembly);
    }

    internal static MelonAssembly Find(Assembly assembly)
    {
        if (assembly == null)
            return null;

        lock (Known)
            return Known.Find(x => x.Assembly == assembly);
    }

    /// <summary>
    /// Loads the assembly at <paramref name="path"/> and finds its melons. The melons are created but
    /// not started; call <see cref="MelonBase.Register"/> on them, or use
    /// <c>Kiln.Modding.AddonLoader.LoadFile</c> to do both in one step.
    /// </summary>
    public static MelonAssembly LoadMelonAssembly(string path, bool loadMelons = true)
    {
        if (path == null)
        {
            MelonLogger.Error("Failed to load a melon assembly: no path was given.");
            return null;
        }

        path = Path.GetFullPath(path);

        try
        {
#if NET6_0_OR_GREATER
            var assembly = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
#else
            var assembly = Assembly.LoadFrom(path);
#endif
            return LoadMelonAssembly(path, assembly, loadMelons);
        }
        catch (Exception failure)
        {
            MelonLogger.Error("Failed to load the melon assembly at '" + path + "':\n" + failure);
            return null;
        }
    }

    /// <summary>Loads an assembly from memory and finds its melons. See <see cref="LoadMelonAssembly(string, bool)"/>.</summary>
    public static MelonAssembly LoadRawMelonAssembly(string path, byte[] assemblyData, byte[] symbolsData = null, bool loadMelons = true)
    {
        if (assemblyData == null)
        {
            MelonLogger.Error("Failed to load a melon assembly: no assembly data was given.");
            return null;
        }

        try
        {
            var assembly = symbolsData == null ? Assembly.Load(assemblyData) : Assembly.Load(assemblyData, symbolsData);
            return LoadMelonAssembly(path, assembly, loadMelons);
        }
        catch (Exception failure)
        {
            MelonLogger.Error("Failed to load a melon assembly from memory:\n" + failure);
            return null;
        }
    }

    /// <summary>Finds the melons of an assembly that is already loaded.</summary>
    public static MelonAssembly LoadMelonAssembly(string path, Assembly assembly, bool loadMelons = true)
    {
        if (assembly == null)
        {
            MelonLogger.Error("Failed to load a melon assembly: the assembly is null.");
            return null;
        }

        MelonAssembly known;
        lock (Known)
        {
            known = Known.Find(x => x.Assembly == assembly);
            if (known == null)
            {
                known = new MelonAssembly(assembly, path);
                Known.Add(known);
            }
        }

        if (loadMelons)
            known.LoadMelons();

        return known;
    }

    #endregion

    #region Instance

    private readonly List<MelonBase> _melons = new List<MelonBase>();
    private readonly List<RottenMelon> _rotten = new List<RottenMelon>();
    private bool _melonsLoaded;

    /// <summary>Raised once no melon of this assembly is registered any more.</summary>
    public readonly MelonEvent OnUnregister = new MelonEvent();

    /// <summary>True when the assembly carries [HarmonyDontPatchAll]; Kiln then leaves its patch classes alone.</summary>
    public bool HarmonyDontPatchAll { get; private set; }

    /// <summary>The SHA-256 of the assembly file in upper-case hex, or null for an assembly without a file.</summary>
    public string Hash { get; private set; }

    public Assembly Assembly { get; private set; }

    /// <summary>The file the assembly came from, or an empty string.</summary>
    public string Location { get; private set; }

    public ReadOnlyCollection<MelonBase> LoadedMelons => _melons.AsReadOnly();

    /// <summary>Melons that were declared but could not be created, with the reason.</summary>
    public ReadOnlyCollection<RottenMelon> RottenMelons => _rotten.AsReadOnly();

    private MelonAssembly(Assembly assembly, string location)
    {
        Assembly = assembly;

        if (string.IsNullOrEmpty(location))
        {
            try { location = assembly.Location; }
            catch (NotSupportedException) { location = null; } // dynamic assemblies have no location
        }

        Location = location ?? "";
        Hash = MelonUtils.ComputeSimpleSHA256Hash(Location);
        HarmonyDontPatchAll = Single<HarmonyDontPatchAllAttribute>() != null;
    }

    /// <summary>Unloads every melon of this assembly.</summary>
    /// <param name="reason">Shown in the log.</param>
    /// <param name="silent">Has no effect: Kiln always logs an unload.</param>
    public void UnregisterMelons(string reason = null, bool silent = false)
    {
        foreach (var melon in _melons.ToArray())
            melon.Driver?.Addon.Unload(reason);
    }

    /// <summary>Called by a melon's driver when it has been torn down.</summary>
    internal void NoteUnregistered()
    {
        if (!_melons.Exists(x => x.Registered))
            OnUnregister.Invoke();
    }

    /// <summary>
    /// Creates the melons this assembly declares. They are filled in from the assembly's attributes but
    /// not started. Does nothing the second time.
    /// </summary>
    public void LoadMelons()
    {
        if (_melonsLoaded)
            return;
        _melonsLoaded = true;

        OnAssemblyResolving.Invoke(Assembly);

        var resolvers = CustomMelonResolvers?.GetInvocationList();
        if (resolvers != null)
        {
            foreach (LemonFunc<Assembly, ResolvedMelons> resolver in resolvers)
            {
                var resolved = resolver(Assembly);
                if (resolved == null)
                    continue;

                _melons.AddRange(resolved.loadedMelons);
                _rotten.AddRange(resolved.rottenMelons);
            }
        }

        CreateDeclaredMelon();

        // Mods mark their injected Il2Cpp types with attributes instead of registering them by hand.
        Il2CppRegistration.Queue(Assembly);

        if (_rotten.Count == 0)
            return;

        MelonLogger.Error("Failed to load " + _rotten.Count + " " + "melon".MakePlural(_rotten.Count) + " from " + Path.GetFileName(Location) + ":");
        foreach (var rotten in _rotten)
        {
            string name = rotten.type != null ? rotten.type.FullName : rotten.assembly?.GetName().Name;
            MelonLogger.Error("Failed to load melon '" + name + "': " + rotten.errorMessage);
            if (!string.IsNullOrEmpty(rotten.exception))
                MelonLogger.Error(rotten.exception);
        }
    }

    // MelonLoader uses the first [MelonInfo] of an assembly and ignores any others; so does this.
    private void CreateDeclaredMelon()
    {
        MelonInfoAttribute info;
        try
        {
            info = Single<MelonInfoAttribute>();
        }
        catch (Exception failure)
        {
            _rotten.Add(new RottenMelon(Assembly, "The [MelonInfo] attribute could not be read.", failure));
            return;
        }

        if (info == null || info.SystemType == null || !info.SystemType.IsSubclassOf(typeof(MelonBase)))
            return;

        var type = info.SystemType;
        if (type == typeof(MelonMod) || type == typeof(MelonPlugin) || type.IsAbstract)
        {
            _rotten.Add(new RottenMelon(Assembly, type.FullName + " cannot be used as the melon class; it has to be a concrete subclass."));
            return;
        }

        MelonBase melon;
        try
        {
            melon = (MelonBase)Activator.CreateInstance(type, true);
        }
        catch (Exception failure)
        {
            _rotten.Add(new RottenMelon(type, "Failed to create an instance of the melon.", failure is TargetInvocationException && failure.InnerException != null ? failure.InnerException : failure));
            return;
        }

        var colour = Single<MelonColorAttribute>();
        var authorColour = Single<MelonAuthorColorAttribute>();

        melon.Info = info;
        melon.MelonAssembly = this;
        melon.AdditionalCredits = Single<MelonAdditionalCreditsAttribute>();
        melon.Priority = Single<MelonPriorityAttribute>()?.Priority ?? 0;
        melon.ConsoleColor = colour?.DrawingColor ?? MelonLogger.DefaultMelonColor;
        melon.AuthorConsoleColor = authorColour?.DrawingColor ?? MelonLogger.DefaultTextColor;
        melon.HasOwnColour = colour != null;
        melon.HasOwnAuthorColour = authorColour != null;
        melon.SupportedProcesses = All<MelonProcessAttribute>();
        melon.Games = All<MelonGameAttribute>();
        melon.SupportedGameVersions = All<MelonGameVersionAttribute>();
        melon.SupportedPlatforms = Single<MelonPlatformAttribute>();
        melon.SupportedDomain = Single<MelonPlatformDomainAttribute>();
        melon.SupportedMLVersion = Single<VerifyLoaderVersionAttribute>();
        melon.SupportedMLBuild = Single<VerifyLoaderBuildAttribute>();
        melon.OptionalDependencies = Single<MelonOptionalDependenciesAttribute>();
        melon.ID = Single<MelonIDAttribute>()?.ID;

        _melons.Add(melon);

        if (!SemVersion.TryParse(info.Version, out _))
            LogBridge.Message((Kiln.Logging.Logger)null, MelonLogger.DefaultTextColor,
                "'" + info.Name + "' has version '" + info.Version + "', which is not a semantic version. Version comparisons against it will not work.");
    }

    internal T Single<T>() where T : Attribute
    {
        var found = Assembly.GetCustomAttributes(typeof(T), false);
        return found.Length == 0 ? null : (T)found[0];
    }

    internal T[] All<T>() where T : Attribute
    {
        var found = Assembly.GetCustomAttributes(typeof(T), false);
        var typed = new T[found.Length];
        Array.Copy(found, typed, found.Length);
        return typed;
    }

    #endregion
}

/// <summary>A melon that was declared but could not be loaded, and why.</summary>
public sealed class RottenMelon
{
    public readonly Assembly assembly;
    public readonly Type type;
    public readonly string errorMessage;
    public readonly string exception;

    public RottenMelon(MelonAssembly assembly, string errorMessage) : this(assembly.Assembly, errorMessage, (string)null) { }
    public RottenMelon(MelonAssembly assembly, string errorMessage, string exception) : this(assembly.Assembly, errorMessage, exception) { }
    public RottenMelon(MelonAssembly assembly, string errorMessage, Exception exception) : this(assembly.Assembly, errorMessage, exception?.ToString()) { }

    public RottenMelon(Type type, string errorMessage) : this(type, errorMessage, (string)null) { }
    public RottenMelon(Type type, string errorMessage, Exception exception) : this(type, errorMessage, exception?.ToString()) { }

    public RottenMelon(Type type, string errorMessage, string exception)
    {
        assembly = type.Assembly;
        this.type = type;
        this.errorMessage = errorMessage;
        this.exception = exception;
    }

    public RottenMelon(Assembly assembly, string errorMessage) : this(assembly, errorMessage, (string)null) { }
    public RottenMelon(Assembly assembly, string errorMessage, Exception exception) : this(assembly, errorMessage, exception?.ToString()) { }

    public RottenMelon(Assembly assembly, string errorMessage, string exception)
    {
        this.assembly = assembly;
        this.errorMessage = errorMessage;
        this.exception = exception;
    }
}

/// <summary>What a custom melon resolver returns for one assembly.</summary>
public sealed class ResolvedMelons
{
    public readonly MelonBase[] loadedMelons;
    public readonly RottenMelon[] rottenMelons;

    public ResolvedMelons(MelonBase[] loadedMelons, RottenMelon[] rottenMelons)
    {
        this.loadedMelons = loadedMelons ?? new MelonBase[0];
        this.rottenMelons = rottenMelons ?? new RottenMelon[0];
    }
}
