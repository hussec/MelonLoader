using System;
using System.Collections.Generic;
using System.IO;
using Kiln.Events;
using Kiln.Logging;
using Tomlet;
using Tomlet.Models;

namespace Kiln.Settings;

/// <summary>
/// One TOML file on disk and the groups stored in it. The parsed document is kept so that sections
/// belonging to addons that are not installed right now survive a save untouched.
/// </summary>
internal sealed class SettingsFile
{
    private FileSystemWatcher _watcher;
    private volatile bool _changedOnDisk;
    private DateTime _ignoreChangesUntil;

    internal SettingsFile(string path)
    {
        Path = path;
        Document = TomlDocument.CreateEmpty();
    }

    internal string Path { get; }
    internal TomlDocument Document { get; private set; }
    internal List<SettingsGroup> Groups { get; } = new List<SettingsGroup>();

    internal TomlTable TableFor(string groupId, bool create)
    {
        if (Document.ContainsKey(groupId))
            return Document.GetValue(groupId) as TomlTable;

        if (!create)
            return null;

        var table = new TomlTable();
        Document.PutValue(groupId, table);
        return table;
    }

    /// <summary>Reads the file and applies it to every group stored here. A missing file is not an error.</summary>
    internal void Load()
    {
        if (File.Exists(Path))
        {
            try
            {
                Document = TomlParser.ParseFile(Path);
            }
            catch (Exception failure)
            {
                // Keep running on defaults, and keep the broken file so the user can repair it:
                // Save() refuses to overwrite something that did not parse.
                Log.Core.Error(System.IO.Path.GetFileName(Path) + " has a syntax error and was not loaded. Fix or delete it to save settings again.", failure);
                Unparsable = true;
                return;
            }
        }

        Unparsable = false;
        foreach (var group in Groups.ToArray())
            group.PullAll();

        KilnEvents.SettingsLoaded.Raise(Path);
    }

    private bool Unparsable { get; set; }

    internal void Save()
    {
        if (Unparsable)
            return;

        foreach (var group in Groups.ToArray())
            group.PushAll();

        try
        {
            var folder = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            // Small tables would otherwise be squeezed onto one line, which loses the comments on
            // their values and makes the file harder to edit by hand.
            foreach (var entry in Document.Entries)
                if (entry.Value is TomlTable section)
                    section.ForceNoInline = true;

            // Our own write would otherwise come straight back through the watcher as an "edit".
            _ignoreChangesUntil = DateTime.UtcNow.AddSeconds(1);
            File.WriteAllText(Path, Document.SerializedValue);
        }
        catch (Exception failure)
        {
            Log.Core.Error("Could not save " + Path + ":", failure);
            return;
        }

        KilnEvents.SettingsSaved.Raise(Path);
    }

    /// <summary>Starts noticing edits made outside the game, so they apply without a restart.</summary>
    internal void Watch()
    {
        if (_watcher != null)
            return;

        try
        {
            var folder = System.IO.Path.GetDirectoryName(Path);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return;

            _watcher = new FileSystemWatcher(folder, System.IO.Path.GetFileName(Path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            _watcher.Changed += OnDiskChange;
            _watcher.Created += OnDiskChange;
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception failure)
        {
            // Not every platform or Mono build can watch files. Live reload is a convenience only.
            Log.Core.Debug("Live reload is unavailable for " + Path + ": " + failure.Message);
            _watcher = null;
        }
    }

    private void OnDiskChange(object sender, FileSystemEventArgs args)
    {
        // Watcher callbacks arrive on a pool thread. Only raise a flag here; the reload itself happens
        // on the main thread, where addons expect their settings to change.
        if (DateTime.UtcNow >= _ignoreChangesUntil)
            _changedOnDisk = true;
    }

    /// <summary>Called on the main thread once per frame.</summary>
    internal void ApplyPendingChanges()
    {
        if (!_changedOnDisk)
            return;
        _changedOnDisk = false;

        Log.Core.Debug(System.IO.Path.GetFileName(Path) + " changed on disk; reloading.");
        Load();
    }

    internal void StopWatching()
    {
        if (_watcher == null)
            return;

        try
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
        }
        catch (Exception)
        {
            // Shutting down regardless.
        }
        _watcher = null;
    }
}
