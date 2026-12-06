using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using Kiln.Events;

namespace Kiln.Settings;

/// <summary>
/// User-editable settings for addons, stored as TOML in UserData.
/// <code>
/// var group = KilnSettings.Group("MyMod");
/// var speed = group.Add("Speed", 1.5f, description: "Movement multiplier");
/// </code>
/// Values are written when the game closes, and edits to the file apply while the game is running.
/// </summary>
public static class KilnSettings
{
    public const string DefaultFileName = "KilnSettings.cfg";

    private static readonly object Gate = new object();
    private static readonly List<SettingsGroup> AllGroups = new List<SettingsGroup>();
    private static readonly List<SettingsFile> Files = new List<SettingsFile>();
    private static bool _watching;

    /// <summary>The shared file groups are stored in unless they ask for their own.</summary>
    public static string DefaultFilePath => Path.Combine(Paths.UserDataDirectory, DefaultFileName);

    public static ReadOnlyCollection<SettingsGroup> Groups
    {
        get { lock (Gate) return new List<SettingsGroup>(AllGroups).AsReadOnly(); }
    }

    /// <summary>Returns the group with this id, creating it in the shared file when it does not exist yet.</summary>
    public static SettingsGroup Group(string id, string title = null)
    {
        if (string.IsNullOrEmpty(id))
            throw new ArgumentException("A settings group needs an id.", nameof(id));

        lock (Gate)
        {
            var existing = FindLocked(id);
            if (existing != null)
                return existing;

            var file = FileForLocked(DefaultFilePath);
            var group = new SettingsGroup(id, title, file);
            file.Groups.Add(group);
            AllGroups.Add(group);
            return group;
        }
    }

    /// <summary>The group with this id, or null.</summary>
    public static SettingsGroup Find(string id)
    {
        lock (Gate)
            return FindLocked(id);
    }

    /// <summary>Writes every settings file.</summary>
    public static void Save()
    {
        foreach (var file in FilesSnapshot())
            if (file.Groups.Count > 0)
                file.Save();
    }

    /// <summary>Re-reads every settings file.</summary>
    public static void Load()
    {
        foreach (var file in FilesSnapshot())
            file.Load();
    }

    // ---- driven by the loader --------------------------------------------------------------

    internal static void Initialise()
    {
        SettingsFile shared;
        lock (Gate)
        {
            shared = FileForLocked(DefaultFilePath);
            _watching = true;
            foreach (var file in Files)
                file.Watch();
        }

        shared.Load();
        KilnEvents.Update.Subscribe(ApplyDiskChanges, int.MinValue);
    }

    internal static void Shutdown()
    {
        foreach (var file in FilesSnapshot())
            file.StopWatching();
        Save();
    }

    internal static SettingsFile FileFor(string path)
    {
        if (string.IsNullOrEmpty(path))
            throw new ArgumentException("A settings file needs a path.", nameof(path));

        if (!Path.IsPathRooted(path))
            path = Path.Combine(Paths.UserDataDirectory, path);

        lock (Gate)
            return FileForLocked(Path.GetFullPath(path));
    }

    private static void ApplyDiskChanges()
    {
        foreach (var file in FilesSnapshot())
            file.ApplyPendingChanges();
    }

    private static SettingsFile FileForLocked(string path)
    {
        foreach (var file in Files)
            if (string.Equals(file.Path, path, StringComparison.OrdinalIgnoreCase))
                return file;

        var created = new SettingsFile(path);
        Files.Add(created);
        if (_watching)
            created.Watch();
        return created;
    }

    private static SettingsGroup FindLocked(string id)
    {
        foreach (var group in AllGroups)
            if (string.Equals(group.Id, id, StringComparison.Ordinal))
                return group;
        return null;
    }

    private static SettingsFile[] FilesSnapshot()
    {
        lock (Gate)
            return Files.ToArray();
    }
}
