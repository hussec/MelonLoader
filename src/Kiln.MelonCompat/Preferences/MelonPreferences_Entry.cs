using System;
using System.Collections.Generic;
using Kiln.MelonCompat;
using Kiln.Settings;
using Tomlet;
using Tomlet.Exceptions;
using Tomlet.Models;

namespace MelonLoader;

/// <summary>
/// One preference of a <see cref="MelonPreferences_Category"/>.
/// </summary>
/// <remarks>
/// An entry created through a category is a view of a Kiln <c>Setting</c>: the value, title, description
/// and hidden flag live there, so Kiln tools and MelonLoader-style settings screens see the same thing.
/// </remarks>
public abstract class MelonPreferences_Entry
{
    private string _displayName;
    private string _description;
    private bool _hidden;

    public string Identifier { get; internal set; }

    public string DisplayName
    {
        get => Stored != null ? Stored.Title : _displayName;
        set
        {
            _displayName = value;
            if (Stored != null)
                Stored.Title = value;
        }
    }

    /// <summary>Written to the file as a comment above the value.</summary>
    public string Description
    {
        get => Stored != null ? Stored.Description : _description;
        set
        {
            _description = value;
            if (Stored != null)
                Stored.Description = value;
        }
    }

    /// <summary>
    /// A comment MelonLoader writes on the same line as the value. Kiln's settings files only carry the
    /// description above a value, so this text is kept in memory and not written.
    /// </summary>
    public string Comment { get; set; }

    public bool IsHidden
    {
        get => Stored != null ? Stored.Hidden : _hidden;
        set
        {
            _hidden = value;
            if (Stored != null)
                Stored.Hidden = value;
        }
    }

    /// <summary>Leaves the entry out of the file while it holds its default value.</summary>
    public bool DontSaveDefault { get; set; }

    public MelonPreferences_Category Category { get; internal set; }

    public abstract object BoxedValue { get; set; }
    public abstract object BoxedEditedValue { get; set; }

    public Preferences.ValueValidator Validator { get; internal set; }

    public string GetExceptionMessage(string submsg)
        => "Attempted to " + submsg + " " + DisplayName + " when it is a " + GetReflectedType().FullName + "!";

    public abstract Type GetReflectedType();
    public abstract void ResetToDefault();
    public abstract string GetEditedValueAsString();
    public abstract string GetDefaultValueAsString();
    public abstract string GetValueAsString();

    /// <summary>Takes the value from a TOML value. Unreadable values are ignored.</summary>
    public abstract void Load(TomlValue obj);

    /// <summary>Commits the edited value and returns the value as TOML.</summary>
    public abstract TomlValue Save();

    public readonly MelonEvent<object, object> OnEntryValueChangedUntyped = new MelonEvent<object, object>();

    [Obsolete("Please use the OnEntryValueChangedUntyped MelonEvent instead. This will be removed in a future update.", true)]
    public event Action OnValueChangedUntyped;

    [Obsolete] // it raises the retired event alongside the current one
    private void RaiseRetiredUntyped() => OnValueChangedUntyped?.Invoke();

    protected void FireUntypedValueChanged(object old, object neew)
    {
        OnEntryValueChangedUntyped.Invoke(old, neew);
        RaiseRetiredUntyped();
    }

    // ---- the Kiln side ---------------------------------------------------------------------------

    // These are virtual rather than abstract on purpose: an internal abstract member would make it
    // impossible for an assembly built against MelonLoader to derive from this class.

    /// <summary>The Kiln setting behind this entry; null for an entry that belongs to no category.</summary>
    internal virtual Setting Stored => null;

    /// <summary>Creates the Kiln setting in <paramref name="group"/> and reads its value from the file.</summary>
    internal virtual void Attach(SettingsGroup group) { }

    /// <summary>Changes the identifier, moving the entry's Kiln setting to the matching key.</summary>
    internal virtual void Rename(SettingsGroup group, string newIdentifier) => Identifier = newIdentifier;

    /// <summary>Makes the edited value the value, as MelonLoader does when it saves.</summary>
    internal virtual void CommitEdit() => BoxedValue = BoxedEditedValue;

    /// <summary>True when a save should leave this entry out of the file.</summary>
    internal bool SkipWhenSaving
        => GetValueAsString() == null || (DontSaveDefault && GetValueAsString() == GetDefaultValueAsString());
}

public class MelonPreferences_Entry<T> : MelonPreferences_Entry
{
    private Setting<T> _stored;
    private T _unattachedValue;

    public MelonPreferences_Entry() { }

    public T Value
    {
        get => _stored != null ? _stored.Value : _unattachedValue;
        set
        {
            if (_stored != null)
            {
                // The setting validates, compares and reports the change back through Changed below.
                _stored.Value = value;
                return;
            }

            value = Validate(value);
            if (EqualityComparer<T>.Default.Equals(_unattachedValue, value))
                return;

            var previous = _unattachedValue;
            _unattachedValue = value;
            Changed(previous, value);
        }
    }

    /// <summary>A value a settings screen has chosen but not applied yet. It becomes <see cref="Value"/> on save.</summary>
    public T EditedValue { get; set; }

    public T DefaultValue { get; set; }

    public override object BoxedValue
    {
        get => Value;
        set => Value = (T)value;
    }

    public override object BoxedEditedValue
    {
        get => EditedValue;
        set => EditedValue = (T)value;
    }

    public override void ResetToDefault() => Value = DefaultValue;

    public readonly MelonEvent<T, T> OnEntryValueChanged = new MelonEvent<T, T>();

    [Obsolete("Please use the OnEntryValueChanged MelonEvent instead. This will be removed in a future update.", true)]
    public event Action<T, T> OnValueChanged;

    [Obsolete] // it raises the retired event alongside the current one
    private void RaiseRetired(T previous, T current) => OnValueChanged?.Invoke(previous, current);

    public override Type GetReflectedType() => typeof(T);
    public override string GetEditedValueAsString() => EditedValue?.ToString();
    public override string GetDefaultValueAsString() => DefaultValue?.ToString();
    public override string GetValueAsString() => Value?.ToString();

    public override void Load(TomlValue obj)
    {
        try
        {
            Value = TomletMain.To<T>(obj);
        }
        catch (TomlException)
        {
            // A value of the wrong shape in the file leaves the entry as it was.
        }
    }

    public override TomlValue Save()
    {
        CommitEdit();

        var stored = TomletMain.ValueFrom(Value);
        stored.Comments.PrecedingComment = Description;
        stored.Comments.InlineComment = Comment?.Replace('\n', ' ');
        return stored;
    }

    internal override Setting Stored => _stored;

    internal override void Attach(SettingsGroup group)
    {
        _unattachedValue = DefaultValue;
        EditedValue = DefaultValue;

        var setting = group.Add(PreferenceStore.KeyFor(Identifier), DefaultValue, DisplayName, Description, IsHidden, false, Validate);

        // From here on the setting owns the value. Adding it has already read the file, so pick up
        // whatever it found before listening for further changes.
        _stored = setting;
        EditedValue = setting.Value;
        setting.ValueChanged += Changed;
    }

    internal override void Rename(SettingsGroup group, string newIdentifier)
    {
        if (_stored == null)
        {
            Identifier = newIdentifier;
            return;
        }

        // A Kiln setting cannot change its id, so the entry moves to a new setting under the new key
        // and takes its value and descriptions along. Nobody is told the value changed: it has not.
        T current = _stored.Value;
        string title = _stored.Title, description = _stored.Description;
        bool hidden = _stored.Hidden;

        _stored.ValueChanged -= Changed;
        group.Remove(_stored.Id);

        Identifier = newIdentifier;
        var setting = group.Add(PreferenceStore.KeyFor(newIdentifier), DefaultValue, title, description, hidden, false, Validate);
        setting.Value = current;
        _stored = setting;
        setting.ValueChanged += Changed;
    }

    internal override void CommitEdit() => Value = EditedValue;

    private T Validate(T value) => Validator == null ? value : (T)Validator.EnsureValid(value);

    private void Changed(T previous, T current)
    {
        EditedValue = current;
        OnEntryValueChanged.Invoke(previous, current);
        RaiseRetired(previous, current);
        FireUntypedValueChanged(previous, current);
    }
}
