using System;
using System.Collections.Generic;
using Tomlet;
using Tomlet.Models;

namespace Kiln.Settings;

/// <summary>One value an addon lets the user change. Create them through <see cref="SettingsGroup.Add{T}"/>.</summary>
public abstract class Setting
{
    internal Setting(SettingsGroup group, string id)
    {
        Group = group;
        Id = id;
    }

    public SettingsGroup Group { get; }

    /// <summary>The key in the settings file. Unique within its group.</summary>
    public string Id { get; }

    /// <summary>Name to show the user. Falls back to <see cref="Id"/>.</summary>
    public string Title { get; set; }

    /// <summary>Written above the value in the file as a comment.</summary>
    public string Description { get; set; }

    /// <summary>Asks settings menus not to show this value. It is still saved.</summary>
    public bool Hidden { get; set; }

    /// <summary>Keeps the value out of the file: it lives for this session only.</summary>
    public bool Transient { get; set; }

    public abstract Type ValueType { get; }
    public abstract object BoxedValue { get; set; }
    public abstract object BoxedDefault { get; }

    /// <summary>Raised after the value changes, whether from code or from the file being edited.</summary>
    public event Action Changed;

    /// <summary>Puts the default value back.</summary>
    public abstract void Reset();

    internal abstract void Read(TomlValue stored);
    internal abstract TomlValue Write();

    private protected void RaiseChanged() => Changed?.Invoke();
}

/// <summary>A typed setting. Any type Tomlet can serialise works: primitives, strings, enums, arrays, lists and plain classes.</summary>
public sealed class Setting<T> : Setting
{
    private readonly Func<T, T> _validator;
    private T _value;

    internal Setting(SettingsGroup group, string id, T defaultValue, Func<T, T> validator) : base(group, id)
    {
        _validator = validator;
        Default = defaultValue;
        _value = defaultValue;
    }

    public T Default { get; }

    public T Value
    {
        get => _value;
        set
        {
            var incoming = _validator == null ? value : _validator(value);
            if (EqualityComparer<T>.Default.Equals(_value, incoming))
                return;

            var previous = _value;
            _value = incoming;
            ValueChanged?.Invoke(previous, incoming);
            RaiseChanged();
        }
    }

    /// <summary>Raised with the old and the new value.</summary>
    public event Action<T, T> ValueChanged;

    public override Type ValueType => typeof(T);

    public override object BoxedValue
    {
        get => _value;
        set => Value = (T)value;
    }

    public override object BoxedDefault => Default;

    public override void Reset() => Value = Default;

    internal override void Read(TomlValue stored)
    {
        // Tomlet will happily describe a whole array or table as text. Where a single piece of text
        // belongs, that is a mistake in the file rather than a value worth keeping.
        if (typeof(T) == typeof(string) && (stored is TomlArray || stored is TomlTable))
            throw new FormatException("expected text, found " + (stored is TomlArray ? "an array" : "a table"));

        Value = TomletMain.To<T>(stored);
    }

    internal override TomlValue Write() => TomletMain.ValueFrom(_value);

    public static implicit operator T(Setting<T> setting) => setting.Value;

    public override string ToString() => _value?.ToString() ?? "";
}
