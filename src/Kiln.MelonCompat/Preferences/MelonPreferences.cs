using System;
using System.Collections.Generic;
using Kiln.MelonCompat;
using MelonLoader.Preferences;

namespace MelonLoader;

/// <summary>
/// The preferences API of MelonLoader, stored through Kiln's settings.
/// </summary>
/// <remarks>
/// Categories are Kiln settings groups kept in UserData/MelonPreferences.cfg, the file MelonLoader itself
/// uses, in the same <c>[Category]</c> / <c>key = value</c> layout. A player's existing settings therefore
/// keep working, in both directions.
/// </remarks>
public static class MelonPreferences
{
    public static readonly List<MelonPreferences_Category> Categories = new List<MelonPreferences_Category>();
    public static readonly List<MelonPreferences_ReflectiveCategory> ReflectiveCategories = new List<MelonPreferences_ReflectiveCategory>();
    public static readonly TomlMapper Mapper = new TomlMapper();

    /// <summary>Raised with the file path after Kiln has loaded any settings file.</summary>
    public static readonly MelonEvent<string> OnPreferencesLoaded = new MelonEvent<string>();

    /// <summary>Raised with the file path after Kiln has saved any settings file.</summary>
    public static readonly MelonEvent<string> OnPreferencesSaved = new MelonEvent<string>();

    /// <summary>Reloads every file that holds a MelonLoader-style category.</summary>
    public static void Load()
    {
        foreach (var file in PreferenceStore.FilesInUse())
            file.Load();
    }

    /// <summary>Applies pending edits and saves every file that holds a MelonLoader-style category.</summary>
    public static void Save()
    {
        foreach (var file in PreferenceStore.FilesInUse())
            PreferenceStore.Save(file);
    }

    public static MelonPreferences_Category CreateCategory(string identifier) => CreateCategory(identifier, null, false);

    public static MelonPreferences_Category CreateCategory(string identifier, string display_name = null) => CreateCategory(identifier, display_name, false);

    /// <summary>Returns the category with this identifier, creating it if needed.</summary>
    /// <param name="should_save">Unused, as in MelonLoader.</param>
    public static MelonPreferences_Category CreateCategory(string identifier, string display_name = null, bool is_hidden = false, bool should_save = true)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new Exception("identifier is null or empty when calling CreateCategory");

        return GetCategory(identifier) ?? new MelonPreferences_Category(identifier, display_name ?? identifier, is_hidden);
    }

    public static MelonPreferences_ReflectiveCategory CreateCategory<T>(string identifier, string display_name = null) where T : new()
        => MelonPreferences_ReflectiveCategory.Create<T>(identifier, display_name);

    [Obsolete]
    public static MelonPreferences_Entry CreateEntry<T>(string category_identifier, string entry_identifier,
        T default_value, string display_name, bool is_hidden)
        => CreateEntry(category_identifier, entry_identifier, default_value, display_name, null, is_hidden, false, null);

    public static MelonPreferences_Entry<T> CreateEntry<T>(string category_identifier, string entry_identifier, T default_value,
        string display_name = null, string description = null, bool is_hidden = false, bool dont_save_default = false,
        ValueValidator validator = null)
    {
        if (string.IsNullOrEmpty(category_identifier))
            throw new Exception("category_identifier is null or empty when calling CreateEntry");
        if (string.IsNullOrEmpty(entry_identifier))
            throw new Exception("entry_identifier is null or empty when calling CreateEntry");

        return CreateCategory(category_identifier)
            .CreateEntry(entry_identifier, default_value, display_name, description, is_hidden, dont_save_default, validator);
    }

    public static MelonPreferences_Category GetCategory(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new Exception("identifier is null or empty when calling GetCategory");

        return Categories.Find(x => x.Identifier.Equals(identifier));
    }

    /// <summary>The object of the reflective category with this identifier, or default.</summary>
    public static T GetCategory<T>(string identifier) where T : new()
    {
        var category = FindReflective(identifier);
        return category == null ? default : category.GetValue<T>();
    }

    public static void SaveCategory<T>(string identifier, bool printmsg = true)
        => FindReflective(identifier)?.SaveToFile(printmsg);

    public static MelonPreferences_Entry GetEntry(string category_identifier, string entry_identifier)
        => GetCategory(category_identifier)?.GetEntry(entry_identifier);

    public static MelonPreferences_Entry<T> GetEntry<T>(string category_identifier, string entry_identifier)
        => GetCategory(category_identifier)?.GetEntry<T>(entry_identifier);

    public static bool HasEntry(string category_identifier, string entry_identifier)
        => GetEntry(category_identifier, entry_identifier) != null;

    public static void SetEntryValue<T>(string category_identifier, string entry_identifier, T value)
    {
        var entry = GetEntry<T>(category_identifier, entry_identifier);
        if (entry != null)
            entry.Value = value;
    }

    public static T GetEntryValue<T>(string category_identifier, string entry_identifier)
    {
        var entry = GetEntry<T>(category_identifier, entry_identifier);
        return entry == null ? default : entry.Value;
    }

    /// <summary>Drops a whole section from a settings file's content; it disappears from disk on the next save.</summary>
    public static void RemoveCategoryFromFile(string filePath, string categoryName)
    {
        if (!string.IsNullOrEmpty(filePath) && !string.IsNullOrEmpty(categoryName))
            PreferenceStore.Open(filePath).Document.Entries.Remove(categoryName);
    }

    private static MelonPreferences_ReflectiveCategory FindReflective(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
            throw new Exception("identifier is null or empty when calling GetCategory");

        return ReflectiveCategories.Find(x => x.Identifier.Equals(identifier));
    }
}
