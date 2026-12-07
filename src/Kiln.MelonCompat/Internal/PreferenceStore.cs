using System;
using System.Collections.Generic;
using System.IO;
using Kiln.Events;
using Kiln.Settings;
using MelonLoader;
using MelonLoader.Preferences;

namespace Kiln.MelonCompat;

/// <summary>
/// The file side of the MelonLoader-style preferences: which Kiln settings file a category lives in, and
/// the few things MelonLoader does around a save that Kiln's settings do not do by themselves.
/// </summary>
internal static class PreferenceStore
{
    private const string DefaultFileName = "MelonPreferences.cfg";

    private static bool _defaultFileRead;

    /// <summary>The file MelonLoader keeps preferences in; kept so existing settings carry over.</summary>
    internal static string DefaultPath => Path.Combine(Paths.UserDataDirectory, DefaultFileName);

    internal static void Connect()
    {
        // Kiln saves all settings when the game closes, without asking anyone first. Running last on
        // Quit gets pending edits and "don't save defaults" applied before that save.
        KilnEvents.Quit.Subscribe(PrepareShutdownSave, int.MaxValue);

        // Reflective categories are not Kiln groups, so nothing refreshes them when a file is reloaded.
        KilnEvents.SettingsLoaded.Subscribe(RefreshReflective, int.MinValue);
    }

    internal static bool IsDefaultFile(string path)
        => string.Equals(Open(path).Path, Open(DefaultPath).Path, StringComparison.OrdinalIgnoreCase);

    /// <summary>Kiln's file object for a path. Relative paths are taken from UserData, as Kiln does.</summary>
    internal static SettingsFile Open(string path)
    {
        var file = KilnSettings.FileFor(path);

        // Kiln reads a file when a group is moved into it and asked to load. MelonPreferences.cfg is
        // read once up front instead, so that entries find their stored values as they are created.
        if (!_defaultFileRead && string.Equals(file.Path, KilnSettings.FileFor(DefaultPath).Path, StringComparison.OrdinalIgnoreCase))
        {
            _defaultFileRead = true;
            file.Load();
        }

        return file;
    }

    internal static SettingsFile FileOf(SettingsGroup group) => group.File;

    /// <summary>The Kiln group behind a category, placed in MelonPreferences.cfg when it is new.</summary>
    internal static SettingsGroup GroupFor(string id, string title)
    {
        var defaultFile = Open(DefaultPath);

        // A group that exists already belongs to someone (a native Kiln addon, or Kiln itself) who
        // chose where it is stored; it is shared as it is rather than moved.
        bool isNew = KilnSettings.Find(id) == null;
        var group = KilnSettings.Group(id, title);
        if (isNew)
            group.UseFile(defaultFile.Path, false);

        return group;
    }

    /// <summary>
    /// The form of an entry identifier that Tomlet accepts as a single key. Plain identifiers pass
    /// through; anything with dots, spaces or other punctuation is quoted so it is not read as a path.
    /// </summary>
    internal static string KeyFor(string identifier)
    {
        bool bare = identifier.Length > 0;
        foreach (char c in identifier)
            bare &= (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';

        if (bare)
            return identifier;

        return identifier.IndexOf('"') >= 0 ? "'" + identifier + "'" : "\"" + identifier + "\"";
    }

    internal static bool RemoveStoredKey(SettingsGroup group, string identifier)
    {
        var table = group.File.TableFor(group.Id, false);
        return table != null && table.Entries.Remove(identifier);
    }

    internal static bool RenameStoredKey(SettingsGroup group, string identifier, string newIdentifier)
    {
        var table = group.File.TableFor(group.Id, false);
        if (table == null || !table.Entries.ContainsKey(identifier) || table.Entries.ContainsKey(newIdentifier))
            return false;

        var value = table.Entries[identifier];
        table.Entries.Remove(identifier);
        table.Entries.Add(newIdentifier, value);
        return true;
    }

    /// <summary>Every Kiln file that currently holds a MelonLoader-style category.</summary>
    internal static List<SettingsFile> FilesInUse()
    {
        var files = new List<SettingsFile>();

        foreach (var category in MelonPreferences.Categories.ToArray())
            if (!files.Contains(category.Group.File))
                files.Add(category.Group.File);

        foreach (var reflective in MelonPreferences.ReflectiveCategories.ToArray())
        {
            var file = Open(reflective.FilePath);
            if (!files.Contains(file))
                files.Add(file);
        }

        return files;
    }

    /// <summary>Saves one file the way MelonLoader would: edits applied, defaults left out where asked.</summary>
    internal static void Save(SettingsFile file)
    {
        var heldBack = Prepare(file);
        try
        {
            file.Save();
        }
        finally
        {
            // Kiln also skips reading a transient setting, so the mark must not outlive the save.
            foreach (var setting in heldBack)
                setting.Transient = false;
        }
    }

    internal static void Announce(string verb, string path)
        => LogBridge.Message((Kiln.Logging.Logger)null, MelonLogger.DefaultTextColor, "MelonPreferences " + verb + " " + path);

    /// <summary>
    /// Applies edited values, pushes reflective categories, and marks the entries that must stay out of
    /// the file as transient for the coming save. Returns the settings it marked.
    /// </summary>
    private static List<Setting> Prepare(SettingsFile file)
    {
        var heldBack = new List<Setting>();

        foreach (var category in MelonPreferences.Categories.ToArray())
        {
            if (file != null && category.Group.File != file)
                continue;

            foreach (var entry in category.Entries.ToArray())
            {
                entry.CommitEdit();

                var setting = entry.Stored;
                if (setting != null && !setting.Transient && entry.SkipWhenSaving)
                {
                    setting.Transient = true;
                    heldBack.Add(setting);
                }
            }
        }

        foreach (var reflective in MelonPreferences.ReflectiveCategories.ToArray())
        {
            if (file != null && Open(reflective.FilePath) != file)
                continue;

            try
            {
                reflective.Push();
            }
            catch (Exception failure)
            {
                MelonLogger.Error("Could not save preferences category '" + reflective.Identifier + "':\n" + failure);
            }
        }

        return heldBack;
    }

    private static void PrepareShutdownSave()
    {
        Prepare(null);

        // A file that holds only reflective categories has no Kiln group, and Kiln's shutdown save
        // passes over files without groups.
        foreach (var file in FilesInUse())
            if (file.Groups.Count == 0)
                file.Save();
    }

    private static void RefreshReflective(string path)
    {
        foreach (var reflective in MelonPreferences.ReflectiveCategories.ToArray())
            if (string.Equals(Open(reflective.FilePath).Path, path, StringComparison.OrdinalIgnoreCase))
                reflective.Pull();
    }
}
