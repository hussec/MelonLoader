using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MelonLoader;

/// <summary>
/// A sectioned key=value file, as mods used for settings before MelonPreferences.
/// </summary>
/// <remarks>
/// MelonLoader hands this to the Windows profile API, which only exists on Windows. This is a plain
/// managed reader and writer that follows the same rules: section and key names ignore case, every
/// read goes back to the file, and every write is saved at once.
/// </remarks>
public class IniFile
{
    private string _path = "";

    public string Path
    {
        get => _path;
        internal set
        {
            if (!File.Exists(value))
                File.WriteAllText(value, "", Encoding.Unicode);
            _path = value;
        }
    }

    public IniFile(string INIPath) { Path = INIPath; }

    public bool HasKey(string section, string name) => Read(section, name) != null;

    public string GetString(string section, string name, string defaultValue = "", bool autoSave = false)
    {
        string value = Read(section, name);
        if (!string.IsNullOrEmpty(value))
            return value;
        if (autoSave)
            SetString(section, name, defaultValue);
        return defaultValue;
    }

    public void SetString(string section, string name, string value) => Write(section, name, value.Trim());

    public int GetInt(string section, string name, int defaultValue = 0, bool autoSave = false)
    {
        if (int.TryParse(Read(section, name), out int value))
            return value;
        if (autoSave)
            SetInt(section, name, defaultValue);
        return defaultValue;
    }

    public void SetInt(string section, string name, int value) => Write(section, name, value.ToString());

    public float GetFloat(string section, string name, float defaultValue = 0f, bool autoSave = false)
    {
        if (float.TryParse(Read(section, name), out float value))
            return value;
        if (autoSave)
            SetFloat(section, name, defaultValue);
        return defaultValue;
    }

    public void SetFloat(string section, string name, float value) => Write(section, name, value.ToString());

    public bool GetBool(string section, string name, bool defaultValue = false, bool autoSave = false)
    {
        string value = GetString(section, name, null);
        if (value == "true" || value == "1")
            return true;
        if (value == "false" || value == "0")
            return false;
        if (autoSave)
            SetBool(section, name, defaultValue);
        return defaultValue;
    }

    public void SetBool(string section, string name, bool value) => Write(section, name, value ? "true" : "false");

    // ---- the file itself -------------------------------------------------------------------------

    private static bool IsSection(string line, out string name)
    {
        string trimmed = line.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
        {
            name = trimmed.Substring(1, trimmed.Length - 2).Trim();
            return true;
        }
        name = null;
        return false;
    }

    private static bool IsEntry(string line, out string key, out string value)
    {
        key = value = null;
        string trimmed = line.TrimStart();
        if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#')
            return false;

        int equals = line.IndexOf('=');
        if (equals <= 0)
            return false;

        key = line.Substring(0, equals).Trim();
        value = line.Substring(equals + 1).Trim();
        return key.Length != 0;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private List<string> Lines()
        => File.Exists(_path) ? new List<string>(File.ReadAllLines(_path)) : new List<string>();

    private string Read(string section, string key)
    {
        bool inside = false;
        foreach (string line in Lines())
        {
            if (IsSection(line, out string name))
                inside = Same(name, section);
            else if (inside && IsEntry(line, out string found, out string value) && Same(found, key))
                return value;
        }
        return null;
    }

    private void Write(string section, string key, string value)
    {
        List<string> lines = Lines();
        string entry = key + "=" + value;

        int sectionStart = -1;
        int sectionEnd = lines.Count;
        for (int i = 0; i < lines.Count; i++)
        {
            if (!IsSection(lines[i], out string name))
                continue;

            if (sectionStart >= 0)
            {
                sectionEnd = i;
                break;
            }
            if (Same(name, section))
                sectionStart = i;
        }

        if (sectionStart < 0)
        {
            lines.Add("[" + section + "]");
            lines.Add(entry);
        }
        else
        {
            int existing = -1;
            for (int i = sectionStart + 1; i < sectionEnd && existing < 0; i++)
                if (IsEntry(lines[i], out string found, out _) && Same(found, key))
                    existing = i;

            if (existing >= 0)
            {
                lines[existing] = entry;
            }
            else
            {
                // After the section's last line that says something, so blank lines stay between sections.
                int insertAt = sectionEnd;
                while (insertAt > sectionStart + 1 && lines[insertAt - 1].Trim().Length == 0)
                    insertAt--;
                lines.Insert(insertAt, entry);
            }
        }

        File.WriteAllLines(_path, lines.ToArray(), Encoding.Unicode);
    }
}
