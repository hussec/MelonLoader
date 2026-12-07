using System;
using System.Collections.Generic;
using Tomlet;
using Tomlet.Models;

namespace MelonLoader.Preferences
{
    /// <summary>Constrains the values a preference entry accepts.</summary>
    public abstract class ValueValidator
    {
        public abstract bool IsValid(object value);

        /// <summary>Returns <paramref name="value"/>, or the closest acceptable value.</summary>
        public abstract object EnsureValid(object value);
    }

    /// <summary>Lets a settings screen discover the bounds of a range without knowing its type.</summary>
    public interface IValueRange
    {
        object MinValue { get; }
        object MaxValue { get; }
    }

    /// <summary>Keeps a value between two bounds, inclusive.</summary>
    public class ValueRange<T> : ValueValidator, IValueRange where T : IComparable
    {
        public T MinValue { get; }
        public T MaxValue { get; }

        public ValueRange(T minValue, T maxValue)
        {
            if (minValue.CompareTo(maxValue) >= 0)
                throw new ArgumentException("The minimum (" + minValue + ") has to be below the maximum (" + maxValue + ").");

            MinValue = minValue;
            MaxValue = maxValue;
        }

        public override bool IsValid(object value)
            => MinValue.CompareTo(value) <= 0 && MaxValue.CompareTo(value) >= 0;

        public override object EnsureValid(object value)
        {
            if (MinValue.CompareTo(value) > 0)
                return MinValue;
            if (MaxValue.CompareTo(value) < 0)
                return MaxValue;
            return value;
        }

        object IValueRange.MinValue => MinValue;
        object IValueRange.MaxValue => MaxValue;
    }
}

namespace MelonLoader
{
    /// <summary>Thin helpers over Tomlet, exposed as <see cref="MelonPreferences.Mapper"/>.</summary>
    public class TomlMapper
    {
        public T[] ReadArray<T>(TomlValue value) => TomletMain.To<T[]>(value);
        public TomlArray WriteArray<T>(T[] value) => (TomlArray)TomletMain.ValueFrom(value);

        public List<T> ReadList<T>(TomlValue value) => TomletMain.To<List<T>>(value);
        public TomlArray WriteList<T>(List<T> value) => (TomlArray)TomletMain.ValueFrom(value);

        public TomlValue ToToml<T>(T value) => TomletMain.ValueFrom(value);
        public T FromToml<T>(TomlValue value) => TomletMain.To<T>(value);
    }
}
