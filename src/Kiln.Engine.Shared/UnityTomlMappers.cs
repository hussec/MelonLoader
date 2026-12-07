using System;
using System.Globalization;
using Tomlet;
using Tomlet.Models;
using UnityEngine;

namespace Kiln.Engine;

/// <summary>
/// Teaches the settings serialiser about Unity's common value types, so a mod can declare, say, a
/// Vector3 or a Color setting directly. Each is stored as a short array of numbers.
/// </summary>
/// <remarks>
/// Values are taken apart and put together through their fields wherever the fields are reachable. On
/// Il2Cpp a constructor or property is a call into the game, and one the game never used may not be
/// there; a field is plain memory.
/// </remarks>
internal static class UnityTomlMappers
{
    internal static void Register()
    {
        // A colour is held by the engine as fractions of one, but written with the 0-255 channels
        // people know from colour pickers. Color32 is the same thing with whole-number channels.
        Fractions<Color>(4,
            c => new[] { c.r * 255f, c.g * 255f, c.b * 255f, c.a * 255f },
            n => new Color { r = n[0] / 255f, g = n[1] / 255f, b = n[2] / 255f, a = n[3] / 255f });

        Integers<Color32>(4, byte.MinValue, byte.MaxValue,
            c => new long[] { c.r, c.g, c.b, c.a },
            n => new Color32 { r = (byte)n[0], g = (byte)n[1], b = (byte)n[2], a = (byte)n[3] });

        Fractions<Vector2>(2,
            v => new[] { v.x, v.y },
            n => new Vector2 { x = n[0], y = n[1] });

        Fractions<Vector3>(3,
            v => new[] { v.x, v.y, v.z },
            n => new Vector3 { x = n[0], y = n[1], z = n[2] });

        Fractions<Vector4>(4,
            v => new[] { v.x, v.y, v.z, v.w },
            n => new Vector4 { x = n[0], y = n[1], z = n[2], w = n[3] });

        Fractions<Quaternion>(4,
            q => new[] { q.x, q.y, q.z, q.w },
            n => new Quaternion { x = n[0], y = n[1], z = n[2], w = n[3] });

        // Rectangles are written as x, y, width, height.
#if IL2CPP
        Fractions<Rect>(4,
            r => new[] { r.m_XMin, r.m_YMin, r.m_Width, r.m_Height },
            n => new Rect { m_XMin = n[0], m_YMin = n[1], m_Width = n[2], m_Height = n[3] });

        Integers<RectInt>(4, int.MinValue, int.MaxValue,
            r => new long[] { r.m_XMin, r.m_YMin, r.m_Width, r.m_Height },
            n => new RectInt { m_XMin = (int)n[0], m_YMin = (int)n[1], m_Width = (int)n[2], m_Height = (int)n[3] });
#else
        // The engine keeps a Rect's fields to itself here. RectInt is left out: it arrived in 2017.2,
        // after the engine version this build is compiled against.
        Fractions<Rect>(4,
            r => new[] { r.x, r.y, r.width, r.height },
            n => new Rect(n[0], n[1], n[2], n[3]));
#endif
    }

    /// <summary>Registers <typeparamref name="T"/> as an array of <paramref name="length"/> decimal numbers.</summary>
    private static void Fractions<T>(int length, Func<T, float[]> split, Func<float[], T> join)
    {
        TomletMain.RegisterMapper<T>(
            value =>
            {
                var array = new TomlArray();
                foreach (var part in split(value))
                    array.ArrayValues.Add(new TomlDouble(Widen(part)));
                return array;
            },
            stored =>
            {
                var array = Expect<T>(stored, length);
                var parts = new float[length];

                for (var i = 0; i < length; i++)
                {
                    // Somebody editing the file by hand will write 1 as readily as 1.0.
                    switch (array[i])
                    {
                        case TomlDouble number:
                            parts[i] = (float)number.Value;
                            break;
                        case TomlLong whole:
                            parts[i] = whole.Value;
                            break;
                        default:
                            throw Mismatch<T>(length, "numbers");
                    }
                }

                return join(parts);
            });
    }

    /// <summary>Registers <typeparamref name="T"/> as an array of <paramref name="length"/> whole numbers within the given bounds.</summary>
    private static void Integers<T>(int length, long lowest, long highest, Func<T, long[]> split, Func<long[], T> join)
    {
        TomletMain.RegisterMapper<T>(
            value =>
            {
                var array = new TomlArray();
                foreach (var part in split(value))
                    array.ArrayValues.Add(new TomlLong(part));
                return array;
            },
            stored =>
            {
                var array = Expect<T>(stored, length);
                var parts = new long[length];

                for (var i = 0; i < length; i++)
                {
                    if (!(array[i] is TomlLong whole) || whole.Value < lowest || whole.Value > highest)
                        throw Mismatch<T>(length, "whole numbers from " + lowest + " to " + highest);

                    parts[i] = whole.Value;
                }

                return join(parts);
            });
    }

    private static TomlArray Expect<T>(TomlValue stored, int length)
    {
        if (stored is TomlArray array && array.Count == length)
            return array;

        throw Mismatch<T>(length, "numbers");
    }

    // Thrown rather than answered with an empty value: whoever is reading the setting can then keep the
    // value it had and tell the user what is wrong with the file.
    private static FormatException Mismatch<T>(int length, string contents)
        => new FormatException("a " + typeof(T).Name + " is written as an array of " + length + " " + contents);

    /// <summary>
    /// Converts through text so that 0.1f is written as 0.1. Widened directly it would come out as
    /// 0.10000000149011612, which is the same number to a computer but not to anyone reading the file.
    /// </summary>
    private static double Widen(float value)
        => double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
