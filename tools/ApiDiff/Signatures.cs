using System;
using System.Collections.Generic;
using System.Text;
using Mono.Cecil;

namespace Kiln.Tools.ApiDiff;

/// <summary>
/// Turns Cecil's types and members into text that is equal exactly when the runtime would treat the
/// two as the same signature. Generic parameters are written by position (!0 for a type's, !!0 for a
/// method's) so that renaming one does not count as a change.
/// </summary>
internal static class Signatures
{
    /// <summary>Maps a type reference to the assembly it should be considered to live in, or null to leave scopes out.</summary>
    internal delegate string ScopeNamer(TypeReference type);

    internal static string Type(TypeReference type, ScopeNamer scope = null)
    {
        var text = new StringBuilder();
        Append(text, type, scope);
        return text.ToString();
    }

    private static void Append(StringBuilder text, TypeReference type, ScopeNamer scope)
    {
        switch (type)
        {
            case null:
                text.Append("<none>");
                return;

            case GenericParameter parameter:
                text.Append(parameter.Type == GenericParameterType.Method ? "!!" : "!").Append(parameter.Position);
                return;

            case ByReferenceType byRef:
                Append(text, byRef.ElementType, scope);
                text.Append('&');
                return;

            case PointerType pointer:
                Append(text, pointer.ElementType, scope);
                text.Append('*');
                return;

            case PinnedType pinned:
                Append(text, pinned.ElementType, scope);
                return;

            case SentinelType sentinel:
                text.Append("...");
                Append(text, sentinel.ElementType, scope);
                return;

            case ArrayType array:
                Append(text, array.ElementType, scope);
                text.Append('[').Append(',', array.Rank - 1).Append(']');
                return;

            case RequiredModifierType required:
                Append(text, required.ElementType, scope);
                text.Append(" modreq(");
                Append(text, required.ModifierType, scope);
                text.Append(')');
                return;

            case OptionalModifierType optional:
                Append(text, optional.ElementType, scope);
                text.Append(" modopt(");
                Append(text, optional.ModifierType, scope);
                text.Append(')');
                return;

            case GenericInstanceType instance:
                Append(text, instance.ElementType, scope);
                text.Append('<');
                for (var i = 0; i < instance.GenericArguments.Count; i++)
                {
                    if (i > 0)
                        text.Append(',');
                    Append(text, instance.GenericArguments[i], scope);
                }
                text.Append('>');
                return;

            case FunctionPointerType function:
                text.Append("fnptr ");
                Append(text, function.ReturnType, scope);
                text.Append('(');
                for (var i = 0; i < function.Parameters.Count; i++)
                {
                    if (i > 0)
                        text.Append(',');
                    Append(text, function.Parameters[i].ParameterType, scope);
                }
                text.Append(')');
                return;
        }

        if (scope != null)
        {
            var owner = scope(type);
            if (owner != null)
                text.Append('[').Append(owner).Append(']');
        }
        text.Append(type.FullName);
    }

    /// <summary>Name, generic arity, parameters and return type: what a call site has to match.</summary>
    internal static string Method(MethodReference method, ScopeNamer scope = null)
    {
        var text = new StringBuilder();
        text.Append(method.Name);
        if (method.HasGenericParameters)
            text.Append("``").Append(method.GenericParameters.Count);
        else if (method is GenericInstanceMethod)
            throw new ArgumentException("Pass the element method, not an instantiation.");

        text.Append('(');
        for (var i = 0; i < method.Parameters.Count; i++)
        {
            if (i > 0)
                text.Append(", ");
            Append(text, method.Parameters[i].ParameterType, scope);
        }
        text.Append(") : ");
        Append(text, method.ReturnType, scope);
        return text.ToString();
    }

    internal static string Field(FieldReference field, ScopeNamer scope = null)
        => field.Name + " : " + Type(field.FieldType, scope);

    internal static string Property(PropertyDefinition property, ScopeNamer scope = null)
    {
        var text = new StringBuilder(property.Name);
        if (property.HasParameters)
        {
            text.Append('[');
            for (var i = 0; i < property.Parameters.Count; i++)
            {
                if (i > 0)
                    text.Append(", ");
                Append(text, property.Parameters[i].ParameterType, scope);
            }
            text.Append(']');
        }
        text.Append(" : ");
        Append(text, property.PropertyType, scope);
        return text.ToString();
    }

    internal static string Event(EventDefinition evt, ScopeNamer scope = null)
        => evt.Name + " : " + Type(evt.EventType, scope);

    internal static string Constant(object value)
    {
        switch (value)
        {
            case null: return "null";
            case string s: return "\"" + s + "\"";
            case bool b: return b ? "true" : "false";
            case IFormattable f: return f.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
            default: return value.ToString();
        }
    }

    internal static string Join(IEnumerable<string> parts, string separator = ", ")
        => string.Join(separator, parts);
}
