using System;
using Kiln.MelonCompat;
using Tomlet;
using Tomlet.Exceptions;
using Tomlet.Models;

namespace MelonLoader.Preferences;

/// <summary>
/// A category whose content is one plain object, written to the file as a table by Tomlet.
/// </summary>
/// <remarks>
/// Kiln's settings have no counterpart for this, so the object is read from and written to the settings
/// file's document directly. It therefore does not show up as a Kiln settings group.
/// </remarks>
public class MelonPreferences_ReflectiveCategory
{
    private readonly Type _type;
    private object _value;

    /// <summary>The file this category was moved to, or null while it lives in MelonPreferences.cfg.</summary>
    private string _ownPath;

    public string Identifier { get; internal set; }
    public string DisplayName { get; internal set; }

    internal string FilePath => _ownPath ?? PreferenceStore.DefaultPath;

    internal static MelonPreferences_ReflectiveCategory Create<T>(string categoryName, string displayName)
        => new MelonPreferences_ReflectiveCategory(typeof(T), categoryName, displayName);

    private MelonPreferences_ReflectiveCategory(Type type, string categoryName, string displayName)
    {
        _type = type;
        Identifier = categoryName;
        DisplayName = displayName;

        Pull();
        MelonPreferences.ReflectiveCategories.Add(this);
    }

    /// <summary>The stored object, or default when <typeparamref name="T"/> is not the category's type.</summary>
    public T GetValue<T>() where T : new()
    {
        if (typeof(T) != _type)
            return default;

        _value ??= Activator.CreateInstance(_type);
        return (T)_value;
    }

    /// <summary>Reads the object from the file's current content; keeps the present one if the table is unreadable.</summary>
    internal void Pull()
    {
        var table = PreferenceStore.Open(FilePath).TableFor(Identifier, false);
        if (table == null)
        {
            _value ??= Activator.CreateInstance(_type);
            return;
        }

        try
        {
            _value = TomletMain.To(_type, table);
        }
        catch (TomlException)
        {
            _value ??= Activator.CreateInstance(_type);
        }
    }

    /// <summary>Writes the object into the file's document, ready for the next save.</summary>
    internal void Push()
    {
        _value ??= Activator.CreateInstance(_type);

        TomlValue stored = TomletMain.ValueFrom(_type, _value);
        if (stored is TomlTable table)
            table.ForceNoInline = true;

        PreferenceStore.Open(FilePath).Document.PutValue(Identifier, stored);
    }

    public void SetFilePath(string filepath, bool autoload = true, bool printmsg = true)
    {
        _ownPath = string.IsNullOrEmpty(filepath) || PreferenceStore.IsDefaultFile(filepath) ? null : PreferenceStore.Open(filepath).Path;

        if (autoload)
            LoadFromFile(printmsg);
    }

    public void ResetFilePath()
    {
        if (_ownPath == null)
            return;

        _ownPath = null;
        LoadFromFile(false);
    }

    public void SaveToFile(bool printmsg = true)
    {
        PreferenceStore.Save(PreferenceStore.Open(FilePath));
        if (printmsg)
            PreferenceStore.Announce("saved to", FilePath);
    }

    public void LoadFromFile(bool printmsg = true)
    {
        // Loading the file raises Kiln's SettingsLoaded, on which every reflective category of that
        // file pulls its object again, this one included.
        PreferenceStore.Open(FilePath).Load();
        if (printmsg)
            PreferenceStore.Announce("loaded from", FilePath);
    }

    /// <summary>Stops live reloading of the file this category was moved to. Does nothing for MelonPreferences.cfg.</summary>
    public void DestroyFileWatcher()
    {
        if (_ownPath != null)
            PreferenceStore.Open(_ownPath).StopWatching();
    }
}
