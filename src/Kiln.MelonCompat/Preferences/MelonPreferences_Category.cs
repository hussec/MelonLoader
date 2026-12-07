using System;
using System.Collections.Generic;
using Kiln.MelonCompat;
using Kiln.Settings;

namespace MelonLoader;

/// <summary>
/// A named group of preferences, stored as one <c>[Section]</c> of a settings file.
/// </summary>
/// <remarks>
/// Backed by a Kiln <c>SettingsGroup</c> with the same id. Unless moved with <see cref="SetFilePath(string)"/>
/// the group lives in UserData/MelonPreferences.cfg, the file MelonLoader uses, so settings carry over.
/// </remarks>
public class MelonPreferences_Category
{
    public readonly List<MelonPreferences_Entry> Entries = new List<MelonPreferences_Entry>();

    internal readonly SettingsGroup Group;

    public string Identifier { get; internal set; }

    public string DisplayName
    {
        get => Group.Title;
        set => Group.Title = value;
    }

    public bool IsHidden
    {
        get => Group.Hidden;
        set => Group.Hidden = value;
    }

    /// <summary>
    /// Asks MelonLoader to write the category as an inline table. Kiln always writes a full
    /// <c>[Section]</c>, so the flag is remembered but has no effect on the file.
    /// </summary>
    public bool IsInlined { get; set; }

    internal MelonPreferences_Category(string identifier, string displayName, bool isHidden)
    {
        Identifier = identifier;
        Group = PreferenceStore.GroupFor(identifier, displayName);
        Group.Hidden = isHidden;
        MelonPreferences.Categories.Add(this);
    }

    public MelonPreferences_Entry CreateEntry<T>(string identifier, T default_value, string display_name, bool is_hidden)
        => CreateEntry(identifier, default_value, display_name, null, is_hidden, false, null, null);

    public MelonPreferences_Entry<T> CreateEntry<T>(string identifier, T default_value, string display_name,
        string description, bool is_hidden, bool dont_save_default, Preferences.ValueValidator validator)
        => CreateEntry(identifier, default_value, display_name, description, is_hidden, dont_save_default, validator, null);

    /// <summary>Adds a preference and reads its stored value, if the file has one.</summary>
    /// <param name="oldIdentifier">A former name of this entry; a value stored under it is moved to the new name.</param>
    public MelonPreferences_Entry<T> CreateEntry<T>(string identifier, T default_value, string display_name = null,
        string description = null, bool is_hidden = false, bool dont_save_default = false, Preferences.ValueValidator validator = null, string oldIdentifier = null)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new Exception("identifier is null or empty when calling CreateEntry");

        display_name ??= identifier;

        if (GetEntry(identifier) != null)
            throw new Exception("Calling CreateEntry for " + display_name + " when it Already Exists");

        if (validator != null && !validator.IsValid(default_value))
            throw new ArgumentException("Default value '" + default_value + "' is invalid according to the provided ValueValidator!");

        if (oldIdentifier != null)
        {
            if (HasEntry(oldIdentifier))
                throw new Exception("Unable to rename '" + oldIdentifier + "' when it got already loaded");

            PreferenceStore.RenameStoredKey(Group, oldIdentifier, identifier);
        }

        var entry = new MelonPreferences_Entry<T>
        {
            Identifier = identifier,
            DisplayName = display_name,
            Description = description,
            IsHidden = is_hidden,
            DontSaveDefault = dont_save_default,
            Category = this,
            DefaultValue = default_value,
            Validator = validator,
        };

        entry.Attach(Group);
        Entries.Add(entry);
        return entry;
    }

    /// <summary>Removes an entry and its stored value. Returns whether the file had a value for it.</summary>
    public bool DeleteEntry(string identifier)
    {
        var entry = GetEntry(identifier);
        if (entry != null)
        {
            Entries.Remove(entry);
            Group.Remove(PreferenceStore.KeyFor(identifier));
        }

        return PreferenceStore.RemoveStoredKey(Group, identifier);
    }

    /// <summary>
    /// Moves a stored value from one key to another. An entry that is already loaded keeps its Kiln
    /// setting, whose id cannot change, so only its <see cref="MelonPreferences_Entry.Identifier"/> and
    /// the stored key are renamed; the setting follows on the next start.
    /// </summary>
    public bool RenameEntry(string identifier, string newIdentifier)
    {
        var entry = GetEntry(identifier);
        if (entry != null)
            entry.Identifier = newIdentifier;

        return PreferenceStore.RenameStoredKey(Group, identifier, newIdentifier);
    }

    public MelonPreferences_Entry GetEntry(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new Exception("identifier cannot be null or empty when calling GetEntry");

        return Entries.Find(x => x.Identifier.Equals(identifier));
    }

    public MelonPreferences_Entry<T> GetEntry<T>(string identifier) => (MelonPreferences_Entry<T>)GetEntry(identifier);

    public bool HasEntry(string identifier) => GetEntry(identifier) != null;

    public void SetFilePath(string filepath) => SetFilePath(filepath, true, true);
    public void SetFilePath(string filepath, bool autoload) => SetFilePath(filepath, autoload, true);

    /// <summary>Stores this category in a file of its own.</summary>
    public void SetFilePath(string filepath, bool autoload, bool printmsg)
    {
        if (string.IsNullOrEmpty(filepath))
        {
            ResetFilePath();
            return;
        }

        Group.UseFile(filepath, autoload);
        if (autoload && printmsg)
            PreferenceStore.Announce("loaded from", Group.FilePath);
    }

    /// <summary>Moves this category back into MelonPreferences.cfg.</summary>
    public void ResetFilePath() => Group.UseFile(PreferenceStore.DefaultPath, true);

    public void SaveToFile(bool printmsg = true)
    {
        PreferenceStore.Save(PreferenceStore.FileOf(Group));
        if (printmsg)
            PreferenceStore.Announce("saved to", Group.FilePath);
    }

    public void LoadFromFile(bool printmsg = true)
    {
        Group.Load();
        if (printmsg)
            PreferenceStore.Announce("loaded from", Group.FilePath);
    }

    /// <summary>
    /// Stops live reloading of the file this category was moved to with <see cref="SetFilePath(string)"/>.
    /// As in MelonLoader, it does nothing for a category that lives in the shared MelonPreferences.cfg.
    /// </summary>
    public void DestroyFileWatcher()
    {
        if (!PreferenceStore.IsDefaultFile(Group.FilePath))
            PreferenceStore.FileOf(Group).StopWatching();
    }
}
