using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Kiln.Logging;
using Tomlet.Models;

namespace Kiln.Settings;

/// <summary>A named table of settings, normally one per addon. Becomes a <c>[Section]</c> in the file.</summary>
public sealed class SettingsGroup
{
    private readonly List<Setting> _settings = new List<Setting>();

    internal SettingsGroup(string id, string title, SettingsFile file)
    {
        Id = id;
        Title = string.IsNullOrEmpty(title) ? id : title;
        File = file;
    }

    /// <summary>The section name in the file. Unique across all groups.</summary>
    public string Id { get; }

    public string Title { get; set; }

    /// <summary>Asks settings menus not to show this group.</summary>
    public bool Hidden { get; set; }

    internal SettingsFile File { get; private set; }

    /// <summary>Full path of the file this group is stored in.</summary>
    public string FilePath => File.Path;

    public ReadOnlyCollection<Setting> Settings
    {
        get { lock (_settings) return new List<Setting>(_settings).AsReadOnly(); }
    }

    /// <summary>
    /// Defines a setting, or returns the existing one with that id. If the file already holds a value
    /// for it, that value is applied straight away.
    /// </summary>
    /// <param name="validator">Optional: receives every incoming value and returns the one to actually store (clamping, for example).</param>
    public Setting<T> Add<T>(string id, T defaultValue, string title = null, string description = null,
        bool hidden = false, bool transient = false, Func<T, T> validator = null)
    {
        if (string.IsNullOrEmpty(id))
            throw new ArgumentException("A setting needs an id.", nameof(id));

        Setting<T> setting;
        lock (_settings)
        {
            var existing = Find(id);
            if (existing != null)
            {
                return existing as Setting<T>
                    ?? throw new InvalidOperationException("Setting '" + Id + "." + id + "' already exists with type " + existing.ValueType.Name + ".");
            }

            setting = new Setting<T>(this, id, defaultValue, validator)
            {
                Title = string.IsNullOrEmpty(title) ? id : title,
                Description = description,
                Hidden = hidden,
                Transient = transient,
            };
            _settings.Add(setting);
        }

        Pull(setting);
        return setting;
    }

    /// <summary>The setting with this id and type, or null.</summary>
    public Setting<T> Get<T>(string id) => Get(id) as Setting<T>;

    public Setting Get(string id)
    {
        lock (_settings)
            return Find(id);
    }

    public bool Has(string id) => Get(id) != null;

    /// <summary>Shorthand for reading a value that is known to exist.</summary>
    public T Value<T>(string id)
    {
        var setting = Get<T>(id);
        if (setting == null)
            throw new KeyNotFoundException("No setting '" + Id + "." + id + "' of type " + typeof(T).Name + ".");
        return setting.Value;
    }

    /// <summary>Forgets a setting. Its value stays in the file until the next save.</summary>
    public bool Remove(string id)
    {
        lock (_settings)
        {
            var setting = Find(id);
            return setting != null && _settings.Remove(setting);
        }
    }

    /// <summary>
    /// Stores this group in a file of its own instead of the shared one. Relative paths are taken from UserData.
    /// </summary>
    /// <param name="load">Read values from the new file immediately, if it exists.</param>
    public void UseFile(string path, bool load = true)
    {
        var target = KilnSettings.FileFor(path);
        if (ReferenceEquals(target, File))
            return;

        File.Groups.Remove(this);
        File = target;
        File.Groups.Add(this);

        if (load)
            Load();
    }

    /// <summary>Writes the file this group lives in.</summary>
    public void Save() => File.Save();

    /// <summary>Re-reads the file this group lives in.</summary>
    public void Load() => File.Load();

    // ---- file exchange ---------------------------------------------------------------------

    /// <summary>Applies the stored value for one setting, if the file has one.</summary>
    private void Pull(Setting setting)
    {
        var table = File.TableFor(Id, create: false);
        if (table == null || setting.Transient || !table.ContainsKey(setting.Id))
            return;

        try
        {
            setting.Read(table.GetValue(setting.Id));
        }
        catch (Exception failure)
        {
            Log.Core.Warn("Setting " + Id + "." + setting.Id + " in " + System.IO.Path.GetFileName(File.Path)
                + " could not be read (" + failure.Message + "); using " + (setting.BoxedValue ?? "its default") + ".");
        }
    }

    internal void PullAll()
    {
        foreach (var setting in Settings)
            Pull(setting);
    }

    internal void PushAll()
    {
        var table = File.TableFor(Id, create: true);
        foreach (var setting in Settings)
        {
            if (setting.Transient)
                continue;

            try
            {
                var stored = setting.Write();
                if (!string.IsNullOrEmpty(setting.Description))
                    stored.Comments.PrecedingComment = setting.Description;
                table.PutValue(setting.Id, stored);
            }
            catch (Exception failure)
            {
                Log.Core.Warn("Setting " + Id + "." + setting.Id + " could not be saved: " + failure.Message);
            }
        }
    }

    private Setting Find(string id)
    {
        foreach (var setting in _settings)
            if (string.Equals(setting.Id, id, StringComparison.Ordinal))
                return setting;
        return null;
    }
}
