using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using Kiln.MelonCompat;
using Kiln.Modding;
using MelonLoader.InternalUtils;
using MelonLoader.Logging;
using Semver;

namespace MelonLoader;

/// <summary>
/// The base class of every MelonLoader mod and plugin.
/// </summary>
/// <remarks>
/// Under Kiln an instance of this class is never driven directly by the loader. Each one is paired with
/// a Kiln addon (see <see cref="MelonDriver"/>) which receives Kiln's moments and calls the virtual
/// methods below. Which Kiln moment maps to which method is documented on each one.
/// </remarks>
public abstract class MelonBase
{
    #region Static

    /// <summary>Raised after a melon has completed registration.</summary>
    public static readonly MelonEvent<MelonBase> OnMelonRegistered = new MelonEvent<MelonBase>();

    /// <summary>Raised after a melon has been unregistered.</summary>
    public static readonly MelonEvent<MelonBase> OnMelonUnregistered = new MelonEvent<MelonBase>();

    /// <summary>Raised just before a melon's <see cref="OnEarlyInitializeMelon"/> runs.</summary>
    public static readonly MelonEvent<MelonBase> OnMelonInitializing = new MelonEvent<MelonBase>();

    internal static readonly List<MelonBase> AllRegistered = new List<MelonBase>();

    public static ReadOnlyCollection<MelonBase> RegisteredMelons => Snapshot(AllRegistered).AsReadOnly();

    /// <summary>
    /// Creates a melon that is not declared by an assembly attribute. Call <see cref="Register"/> on the
    /// result to load it.
    /// </summary>
    public static T CreateWrapper<T>(string name, string author, string version, MelonGameAttribute[] games = null, MelonProcessAttribute[] processes = null, int priority = 0, ColorARGB? color = null, ColorARGB? authorColor = null, string id = null) where T : MelonBase, new()
    {
        return new T
        {
            Info = new MelonInfoAttribute(typeof(T), name, version, author),
            MelonAssembly = MelonAssembly.LoadMelonAssembly(null, typeof(T).Assembly),
            Priority = priority,
            ConsoleColor = color ?? MelonLogger.DefaultMelonColor,
            AuthorConsoleColor = authorColor ?? MelonLogger.DefaultTextColor,
            HasOwnColour = color.HasValue,
            HasOwnAuthorColour = authorColor.HasValue,
            SupportedProcesses = processes,
            Games = games,
            ID = id,
        };
    }

    /// <summary>Registers the given melons in priority order.</summary>
    public static void RegisterSorted<T>(IEnumerable<T> melons) where T : MelonBase
    {
        if (melons == null)
            return;

        var ordered = new List<T>(melons);
        var position = new Dictionary<T, int>();
        for (int i = 0; i < ordered.Count; i++)
            position[ordered[i]] = i;

        // List.Sort is not stable; the original position keeps equal priorities in the given order.
        ordered.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : position[a].CompareTo(position[b]));

        foreach (var melon in ordered)
            melon.Register();
    }

    public static MelonBase FindMelon(string melonName, string melonAuthor)
    {
        lock (AllRegistered)
            return AllRegistered.Find(m => m.Info.Name == melonName && m.Info.Author == melonAuthor);
    }

    /// <summary>Runs <paramref name="func"/> on every registered melon, logging failures under the melon that threw.</summary>
    public static void ExecuteAll(LemonAction<MelonBase> func, bool unregisterOnFail = false, string unregistrationReason = null)
        => ExecuteList(func, Snapshot(AllRegistered), unregisterOnFail, unregistrationReason);

    public static void ExecuteList<T>(LemonAction<T> func, List<T> melons, bool unregisterOnFail = false, string unregistrationReason = null) where T : MelonBase
    {
        var failed = new List<T>();

        foreach (var melon in melons.ToArray())
        {
            if (!melon.Registered)
                continue;

            try
            {
                func(melon);
            }
            catch (Exception failure)
            {
                Faults.Report(melon, failure);
                failed.Add(melon);
            }
        }

        if (unregisterOnFail)
            foreach (var melon in failed)
                melon.Unregister(unregistrationReason);
    }

    /// <summary>Calls the method named <paramref name="name"/> on every registered melon that has one.</summary>
    public static void SendMessageAll(string name, params object[] arguments)
    {
        foreach (var melon in Snapshot(AllRegistered))
        {
            if (!melon.Registered)
                continue;

            try
            {
                melon.SendMessage(name, arguments);
            }
            catch (Exception failure)
            {
                Faults.Report(melon, failure);
            }
        }
    }

    /// <summary>Writes the reasons a melon cannot run here to the log.</summary>
    public static void PrintIncompatibilities(Incompatibility[] incompatibilities, MelonBase melon)
    {
        if (incompatibilities == null || incompatibilities.Length == 0)
            return;

        var lines = new List<string> { "'" + melon.Info.Name + " v" + melon.Info.Version + "' is incompatible:" };
        string name = melon.Info.Name;

        foreach (var problem in incompatibilities)
        {
            switch (problem)
            {
                case Incompatibility.Game:
                    lines.Add("- " + name + " is only compatible with the following games:");
                    foreach (var game in melon.Games)
                        lines.Add("    - '" + game.Name + "' by " + game.Developer);
                    break;
                case Incompatibility.GameVersion:
                    lines.Add("- " + name + " is only compatible with the following game versions:");
                    foreach (var version in melon.SupportedGameVersions)
                        lines.Add("    - " + version.Version);
                    break;
                case Incompatibility.ProcessName:
                    lines.Add("- " + name + " is only compatible with the following process names:");
                    foreach (var process in melon.SupportedProcesses)
                        lines.Add("    - '" + process.EXE_Name + "'");
                    break;
                case Incompatibility.Platform:
                    lines.Add("- " + name + " is only compatible with the following platforms:");
                    foreach (var platform in melon.SupportedPlatforms.Platforms)
                        lines.Add("    - " + platform);
                    break;
                case Incompatibility.Domain:
                    lines.Add("- " + name + " is only compatible with the following domain:");
                    lines.Add("    - " + melon.SupportedDomain.Domain);
                    break;
                case Incompatibility.MLVersion:
                    lines.Add("- " + name + " is only compatible with the following MelonLoader versions (this layer reproduces " + CompatInfo.ApiVersionText + "):");
                    lines.Add("    - " + melon.SupportedMLVersion.SemVer + (melon.SupportedMLVersion.IsMinimum ? " or higher" : ""));
                    break;
                case Incompatibility.MLBuild:
                    lines.Add("- " + name + " is pinned to one exact MelonLoader build, which Kiln can never be:");
                    lines.Add("    - " + melon.SupportedMLBuild.HashCode);
                    break;
            }
        }

        foreach (var line in lines)
            LogBridge.Warning((Kiln.Logging.Logger)null, line);
    }

    private static List<T> Snapshot<T>(List<T> source)
    {
        lock (source)
            return new List<T>(source);
    }

    #endregion

    #region Instance

    private static readonly MelonGameAttribute[] NoGames = new MelonGameAttribute[0];
    private static readonly MelonProcessAttribute[] NoProcesses = new MelonProcessAttribute[0];
    private static readonly MelonGameVersionAttribute[] NoVersions = new MelonGameVersionAttribute[0];

    private MelonGameAttribute[] _games = NoGames;
    private MelonProcessAttribute[] _processes = NoProcesses;
    private MelonGameVersionAttribute[] _gameVersions = NoVersions;

    /// <summary>Raised when this melon has completed registration.</summary>
    public readonly MelonEvent OnRegister = new MelonEvent();

    /// <summary>Raised when this melon has been unregistered.</summary>
    public readonly MelonEvent OnUnregister = new MelonEvent();

    public MelonAssembly MelonAssembly { get; internal set; }
    public int Priority { get; internal set; }
    public ColorARGB ConsoleColor { get; internal set; }
    public ColorARGB AuthorConsoleColor { get; internal set; }
    public MelonInfoAttribute Info { get; internal set; }
    public MelonAdditionalCreditsAttribute AdditionalCredits { get; internal set; }

    // A single universal entry means "no restriction", which is stored as an empty list.
    public MelonProcessAttribute[] SupportedProcesses
    {
        get => _processes;
        internal set => _processes = value == null || Array.Exists(value, x => x.Universal) ? NoProcesses : value;
    }

    public MelonGameAttribute[] Games
    {
        get => _games;
        internal set => _games = value == null || Array.Exists(value, x => x.Universal) ? NoGames : value;
    }

    public MelonGameVersionAttribute[] SupportedGameVersions
    {
        get => _gameVersions;
        internal set => _gameVersions = value == null || Array.Exists(value, x => x.Universal) ? NoVersions : value;
    }

    public MelonOptionalDependenciesAttribute OptionalDependencies { get; internal set; }
    public MelonPlatformAttribute SupportedPlatforms { get; internal set; }
    public MelonPlatformDomainAttribute SupportedDomain { get; internal set; }
    public VerifyLoaderVersionAttribute SupportedMLVersion { get; internal set; }
    public VerifyLoaderBuildAttribute SupportedMLBuild { get; internal set; }

    /// <summary>
    /// The Harmony instance Kiln created for the paired addon. Its id is the melon's ID when it has one
    /// and the assembly name otherwise, which differs from the id MelonLoader would have used.
    /// </summary>
    public HarmonyLib.Harmony HarmonyInstance { get; internal set; }

    /// <summary>Logs under the name and colour Kiln shows for this mod.</summary>
    public MelonLogger.Instance LoggerInstance { get; internal set; }

    public string ID { get; internal set; }
    public bool Registered { get; private set; }

    public abstract string MelonTypeName { get; }

    internal bool HasOwnColour;
    internal bool HasOwnAuthorColour;

    /// <summary>The Kiln addon standing in for this melon while it is registered.</summary>
    internal MelonDriver Driver;

    #region Callbacks

    /// <summary>
    /// Runs just before Kiln connects to the engine. For mods that is immediately after
    /// <see cref="OnEarlyInitializeMelon"/>, as in MelonLoader; for plugins it is Kiln's EngineConnecting moment.
    /// </summary>
    public virtual void OnPreSupportModule() { }

    /// <summary>Kiln's Update moment.</summary>
    public virtual void OnUpdate() { }

    /// <summary>Kiln's FixedUpdate moment.</summary>
    public virtual void OnFixedUpdate() { }

    /// <summary>Kiln's LateUpdate moment.</summary>
    public virtual void OnLateUpdate() { }

    /// <summary>Kiln's Gui moment.</summary>
    public virtual void OnGUI() { }

    /// <summary>Kiln's Quitting moment: the game was asked to close.</summary>
    public virtual void OnApplicationQuit() { }

    /// <summary>Runs after any settings file has been saved.</summary>
    public virtual void OnPreferencesSaved() { }

    /// <summary>Runs after the settings file at <paramref name="filepath"/> has been saved.</summary>
    public virtual void OnPreferencesSaved(string filepath) { }

    /// <summary>Runs after any settings file has been loaded.</summary>
    public virtual void OnPreferencesLoaded() { }

    /// <summary>Runs after the settings file at <paramref name="filepath"/> has been loaded.</summary>
    public virtual void OnPreferencesLoaded(string filepath) { }

    /// <summary>Kiln's OnLoad moment: the melon has just been created. Throwing here disables it.</summary>
    public virtual void OnEarlyInitializeMelon() { }

    /// <summary>Kiln's OnReady moment: everything is loaded, the engine is connected and patches are applied.</summary>
    public virtual void OnInitializeMelon() { }

    /// <summary>Kiln's FirstFrame moment.</summary>
    public virtual void OnLateInitializeMelon() { }

    /// <summary>Runs when the melon is unloaded, and when the game closes for good.</summary>
    public virtual void OnDeinitializeMelon() { }

    #endregion

    public Incompatibility[] FindIncompatiblities(MelonGameAttribute game, string processName, string gameVersion,
        string mlVersion, string mlBuildHashCode, MelonPlatformAttribute.CompatiblePlatforms platform,
        MelonPlatformDomainAttribute.CompatibleDomains domain)
        => FindIncompatiblities(game, processName, gameVersion, SemVersion.Parse(mlVersion), mlBuildHashCode, platform, domain);

    /// <summary>Lists what stops this melon from running in the described environment.</summary>
    public Incompatibility[] FindIncompatiblities(MelonGameAttribute game, string processName, string gameVersion,
        SemVersion mlVersion, string mlBuildHashCode, MelonPlatformAttribute.CompatiblePlatforms platform,
        MelonPlatformDomainAttribute.CompatibleDomains domain)
    {
        var found = new List<Incompatibility>();

        // A melon for another game is not also reported for that game's versions, processes and so on.
        if (Games.Length > 0 && !Array.Exists(Games, x => x.IsCompatible(game)))
        {
            found.Add(Incompatibility.Game);
        }
        else
        {
            if (SupportedGameVersions.Length > 0 && !Array.Exists(SupportedGameVersions, x => x.Version == gameVersion))
                found.Add(Incompatibility.GameVersion);
            if (SupportedProcesses.Length > 0 && !Array.Exists(SupportedProcesses, x => x.IsCompatible(processName)))
                found.Add(Incompatibility.ProcessName);
            if (SupportedPlatforms != null && !SupportedPlatforms.IsCompatible(platform))
                found.Add(Incompatibility.Platform);
            if (SupportedDomain != null && !SupportedDomain.IsCompatible(domain))
                found.Add(Incompatibility.Domain);
        }

        if (SupportedMLVersion != null && !SupportedMLVersion.IsCompatible(mlVersion))
            found.Add(Incompatibility.MLVersion);
        else if (SupportedMLBuild != null && !SupportedMLBuild.IsCompatible(mlBuildHashCode))
            found.Add(Incompatibility.MLBuild);

        return found.ToArray();
    }

    public Incompatibility[] FindIncompatiblitiesFromContext()
    {
        return FindIncompatiblities(MelonUtils.CurrentGameAttribute,
            Kiln.Paths.GameExecutableName,
            UnityInformationHandler.GameVersion,
            CompatInfo.ApiVersion,
            MelonUtils.HashCode,
            MelonUtils.CurrentPlatform,
            MelonUtils.CurrentDomain);
    }

    /// <summary>
    /// Loads a melon that was created by hand or by <see cref="MelonAssembly.LoadMelons"/>. Melons that
    /// Kiln found in the Mods or Plugins folder are registered already and return false.
    /// </summary>
    public bool Register()
    {
        if (Registered || Driver != null)
            return false;

        return ManualActivation.Register(this);
    }

    /// <summary>Unloads every melon of this melon's assembly, as MelonLoader does.</summary>
    /// <param name="silent">Has no effect: Kiln always logs an unload.</param>
    public void Unregister(string reason = null, bool silent = false)
    {
        if (!Registered)
            return;

        MelonAssembly.UnregisterMelons(reason, silent);
    }

    /// <summary>Calls the method named <paramref name="name"/> on this melon, if it has one.</summary>
    public object SendMessage(string name, params object[] arguments)
    {
        var method = Info.SystemType.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        return method?.Invoke(method.IsStatic ? null : this, arguments);
    }

    // ---- driven by MelonDriver -----------------------------------------------------------------

    internal void MarkRegistered()
    {
        Registered = true;
        lock (AllRegistered)
            AllRegistered.Add(this);
        TrackByKind(true);
    }

    internal void MarkUnregistered()
    {
        Registered = false;
        lock (AllRegistered)
            AllRegistered.Remove(this);
        TrackByKind(false);
    }

    /// <summary>Keeps the per-kind list (MelonMod.RegisteredMelons, MelonPlugin.RegisteredMelons) in step.</summary>
    private protected virtual void TrackByKind(bool registered) { }

    /// <summary>True for plugins, which Kiln loads in its earlier stage.</summary>
    internal virtual bool IsPlugin => false;

    // The callbacks MelonLoader has retired are marked as errors for anyone compiling against them,
    // but mods built before that still override them. The compiler only lets obsolete code call them.
    [Obsolete] internal void CallRetiredApplicationStart() => OnApplicationStart();
    [Obsolete] internal void CallRetiredApplicationLateStart() => OnApplicationLateStart();
    [Obsolete] internal void CallRetiredSettingsApplied() => OnModSettingsApplied();

    #endregion

    #region Obsolete Members

    /// <summary>Runs at Kiln's FirstFrame moment, just before <see cref="OnLateInitializeMelon"/>.</summary>
    [Obsolete("Please use either the OnLateInitializeMelon callback, or the 'MelonEvents::OnApplicationLateStart' event instead. This will be removed in a future update.", true)]
    public virtual void OnApplicationLateStart() { }

    /// <summary>
    /// For mods: runs at Kiln's OnReady moment, just before <see cref="OnInitializeMelon"/>.
    /// For plugins: runs at Kiln's ModsLoading moment.
    /// </summary>
    [Obsolete("For mods, use OnInitializeMelon instead. For plugins, use OnPreModsLoaded instead. This will be removed in a future update.", true)]
    public virtual void OnApplicationStart() { }

    /// <summary>Runs after settings were saved, after both OnPreferencesSaved overloads.</summary>
    [Obsolete("Please use OnPreferencesSaved instead. This will be removed in a future update.", true)]
    public virtual void OnModSettingsApplied() { }

    [Obsolete("Please use MelonAssembly.Assembly instead. This will be removed in a future update.", true)]
    public Assembly Assembly => MelonAssembly.Assembly;

    [Obsolete("Please use MelonAssembly.HarmonyDontPatchAll instead. This will be removed in a future update.", true)]
    public bool HarmonyDontPatchAll => MelonAssembly.HarmonyDontPatchAll;

    [Obsolete("Please use MelonAssembly.Hash instead. This will be removed in a future update.", true)]
    public string Hash => MelonAssembly.Hash;

    [Obsolete("Please use MelonAssembly.Location instead. This will be removed in a future update.", true)]
    public string Location => MelonAssembly.Location;

    #endregion

    public enum Incompatibility
    {
        MLVersion,
        MLBuild,
        Game,
        GameVersion,
        ProcessName,
        Domain,
        Platform,
    }
}
