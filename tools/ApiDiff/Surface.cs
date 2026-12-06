using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace Kiln.Tools.ApiDiff;

/// <summary>One member a consumer outside the assembly can see.</summary>
internal sealed class ApiMember
{
    /// <summary>Kind, name and signature, e.g. "M:Msg(System.String) : System.Void".</summary>
    public string Key;

    /// <summary>The same with every type prefixed by its assembly.</summary>
    public string ScopedKey;

    /// <summary>Accessibility and the modifiers a caller or overrider depends on.</summary>
    public string Modifiers;

    /// <summary>Kind and bare name, used to suggest "did you mean" when the full key has no match.</summary>
    public string Family;

    /// <summary>True when a derived class or implementer is forced to supply this member.</summary>
    public bool MustBeImplemented;
}

internal sealed class ApiType
{
    public string Name;
    public string Shape;
    public TypeDefinition Definition;

    /// <summary>The assembly that really holds the type when it was reached through a type forward; null otherwise.</summary>
    public string ForwardedTo;

    public readonly Dictionary<string, ApiMember> Members = new Dictionary<string, ApiMember>(StringComparer.Ordinal);
}

/// <summary>Everything in an assembly that code compiled against it could have bound to.</summary>
internal sealed class Surface
{
    public readonly Dictionary<string, ApiType> Types = new Dictionary<string, ApiType>(StringComparer.Ordinal);
    public readonly string AssemblyName;

    private readonly HashSet<string> _forwardedNames = new HashSet<string>(StringComparer.Ordinal);
    private readonly Signatures.ScopeNamer _scope;

    private Surface(AssemblyDefinition assembly)
    {
        AssemblyName = assembly.Name.Name;
        _scope = ScopeOf;
    }

    internal static Surface Read(AssemblyDefinition assembly)
    {
        var surface = new Surface(assembly);
        var module = assembly.MainModule;

        // Forwarded types count as the assembly's own: a consumer's reference to them names this assembly.
        var forwarded = new List<KeyValuePair<TypeDefinition, string>>();
        foreach (var exported in module.ExportedTypes)
        {
            if (!exported.IsForwarder)
                continue;

            TypeDefinition target;
            try
            {
                target = exported.Resolve();
            }
            catch (AssemblyResolutionException)
            {
                target = null;
            }

            if (target == null)
            {
                Console.Error.WriteLine("warning: " + assembly.Name.Name + " forwards " + exported.FullName + " to " + exported.Scope.Name + ", which could not be read.");
                continue;
            }

            surface._forwardedNames.Add(target.FullName);
            if (exported.DeclaringType == null)
                forwarded.Add(new KeyValuePair<TypeDefinition, string>(target, target.Module.Assembly.Name.Name));
        }

        foreach (var type in module.Types)
            surface.AddType(type, null);
        foreach (var pair in forwarded)
            surface.AddType(pair.Key, pair.Value);

        return surface;
    }

    /// <summary>
    /// The assembly a type in a signature belongs to, from a consumer's point of view. The assembly under
    /// inspection and anything it forwards are reported under the one name.
    /// </summary>
    private string ScopeOf(TypeReference type)
    {
        if (_forwardedNames.Contains(type.FullName))
            return AssemblyName;

        switch (type.Scope)
        {
            case AssemblyNameReference reference:
                return NormaliseFramework(reference.Name);
            case ModuleDefinition module:
                var name = module.Assembly.Name.Name;
                return _forwardedNames.Contains(type.FullName) ? AssemblyName : NormaliseFramework(name);
            default:
                return type.Scope?.Name;
        }
    }

    // Inside a forwarded type's own assembly its neighbours are local; from outside they are not. Either
    // way the runtime unifies the framework facades, so those are folded together.
    private static string NormaliseFramework(string name)
    {
        switch (name)
        {
            case "System.Runtime":
            case "System.Private.CoreLib":
            case "netstandard":
            case "mscorlib":
                return "corlib";
            default:
                return name;
        }
    }

    private static bool IsVisible(TypeDefinition type)
    {
        if (type.IsNested)
            return (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly) && IsVisible(type.DeclaringType);
        return type.IsPublic;
    }

    private void AddType(TypeDefinition type, string forwardedTo)
    {
        if (!IsVisible(type))
            return;

        var entry = new ApiType
        {
            Name = type.FullName,
            Shape = DescribeType(type),
            Definition = type,
            ForwardedTo = forwardedTo,
        };
        Types[entry.Name] = entry;

        foreach (var field in type.Fields)
        {
            if (!(field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly))
                continue;
            if (type.IsEnum && field.IsSpecialName)
                continue; // value__ is covered by the enum's underlying type

            var modifiers = Access(field.IsPublic);
            if (field.IsLiteral)
                modifiers += " const = " + Signatures.Constant(field.Constant);
            else
            {
                if (field.IsStatic)
                    modifiers += " static";
                if (field.IsInitOnly)
                    modifiers += " readonly";
            }
            if (type.IsValueType && type.IsExplicitLayout && !field.IsStatic)
                modifiers += " @" + field.Offset;

            Add(entry, "F:", field.Name, Signatures.Field(field), Signatures.Field(field, _scope), modifiers, false);
        }

        foreach (var method in type.Methods)
        {
            if (!(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly))
                continue;

            var modifiers = Access(method.IsPublic);
            if (method.IsStatic)
                modifiers += " static";
            if (method.IsAbstract)
                modifiers += " abstract";
            else if (method.IsVirtual && !method.IsFinal)
                modifiers += " virtual";
            if (method.HasGenericParameters)
            {
                var constraints = Constraints(method.GenericParameters);
                if (constraints.Length > 0)
                    modifiers += " where " + constraints;
            }

            Add(entry, "M:", method.Name, Signatures.Method(method), Signatures.Method(method, _scope), modifiers, method.IsAbstract);
        }

        foreach (var property in type.Properties)
        {
            var getter = Visible(property.GetMethod);
            var setter = Visible(property.SetMethod);
            if (getter == null && setter == null)
                continue;

            var modifiers = "";
            if (getter != null)
                modifiers += Access(getter.IsPublic) + " get; ";
            if (setter != null)
                modifiers += Access(setter.IsPublic) + " set; ";
            if ((getter ?? setter).IsStatic)
                modifiers += "static";

            Add(entry, "P:", property.Name, Signatures.Property(property), Signatures.Property(property, _scope), modifiers.Trim(), false);
        }

        foreach (var evt in type.Events)
        {
            var adder = Visible(evt.AddMethod);
            if (adder == null)
                continue;

            var modifiers = Access(adder.IsPublic) + (adder.IsStatic ? " static" : "");
            Add(entry, "E:", evt.Name, Signatures.Event(evt), Signatures.Event(evt, _scope), modifiers, false);
        }

        foreach (var nested in type.NestedTypes)
            AddType(nested, forwardedTo);
    }

    private static MethodDefinition Visible(MethodDefinition accessor)
        => accessor != null && (accessor.IsPublic || accessor.IsFamily || accessor.IsFamilyOrAssembly) ? accessor : null;

    private static void Add(ApiType type, string kind, string name, string signature, string scopedSignature, string modifiers, bool mustImplement)
    {
        type.Members[kind + signature] = new ApiMember
        {
            Key = kind + signature,
            ScopedKey = kind + scopedSignature,
            Modifiers = modifiers,
            Family = kind + name,
            MustBeImplemented = mustImplement,
        };
    }

    private static string Access(bool isPublic) => isPublic ? "public" : "protected";

    private string DescribeType(TypeDefinition type)
    {
        var parts = new List<string>();
        parts.Add(type.IsNested ? Access(type.IsNestedPublic) : "public");

        if (type.IsEnum)
        {
            parts.Add("enum : " + Signatures.Type(type.Fields.First(f => f.IsSpecialName && !f.IsStatic).FieldType));
            if (type.CustomAttributes.Any(a => a.AttributeType.FullName == "System.FlagsAttribute"))
                parts.Add("[Flags]");
            return Signatures.Join(parts, " ");
        }

        if (type.IsInterface)
            parts.Add("interface");
        else if (type.IsValueType)
        {
            parts.Add("struct");
            if (type.IsExplicitLayout)
                parts.Add("explicit-layout size=" + type.ClassSize + " pack=" + type.PackingSize);
            else if (type.ClassSize > 0 || type.PackingSize > 0)
                parts.Add("size=" + type.ClassSize + " pack=" + type.PackingSize);
        }
        else if (IsDelegate(type))
            parts.Add("delegate");
        else
        {
            if (type.IsAbstract && type.IsSealed)
                parts.Add("static");
            else if (type.IsAbstract)
                parts.Add("abstract");
            else if (type.IsSealed)
                parts.Add("sealed");
            parts.Add("class");
        }

        if (type.HasGenericParameters)
        {
            var constraints = Constraints(type.GenericParameters);
            if (constraints.Length > 0)
                parts.Add("where " + constraints);
        }

        if (!type.IsInterface && !type.IsValueType && type.BaseType != null)
            parts.Add(": " + Signatures.Type(type.BaseType, _scope));

        // Only interfaces a consumer can name matter; the rest are implementation detail.
        var interfaces = type.Interfaces
            .Where(i => IsNameable(i.InterfaceType))
            .Select(i => Signatures.Type(i.InterfaceType, _scope))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        if (interfaces.Length > 0)
            parts.Add("implements " + Signatures.Join(interfaces));

        var usage = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == "System.AttributeUsageAttribute");
        if (usage != null)
        {
            var targets = (AttributeTargets)(int)usage.ConstructorArguments[0].Value;
            var multiple = usage.Properties.Where(p => p.Name == "AllowMultiple").Select(p => (bool)p.Argument.Value).FirstOrDefault();
            parts.Add("[AttributeUsage(" + targets + (multiple ? ", AllowMultiple" : "") + ")]");
        }

        return Signatures.Join(parts, " ");
    }

    private static bool IsNameable(TypeReference type)
    {
        TypeDefinition definition;
        try
        {
            definition = type.Resolve();
        }
        catch (AssemblyResolutionException)
        {
            return true; // from another assembly, so it was public enough to reference
        }
        return definition == null || definition.Module != type.Module || IsVisible(definition);
    }

    private static bool IsDelegate(TypeDefinition type)
        => type.BaseType != null && type.BaseType.FullName == "System.MulticastDelegate";

    private string Constraints(IEnumerable<GenericParameter> parameters)
    {
        var all = new List<string>();
        foreach (var parameter in parameters)
        {
            var rules = new List<string>();
            if (parameter.HasReferenceTypeConstraint)
                rules.Add("class");
            if (parameter.HasNotNullableValueTypeConstraint)
                rules.Add("struct");
            foreach (var constraint in parameter.Constraints)
            {
                var name = Signatures.Type(constraint.ConstraintType, _scope);
                if (!name.EndsWith("System.ValueType", StringComparison.Ordinal))
                    rules.Add(name);
            }
            if (parameter.HasDefaultConstructorConstraint && !parameter.HasNotNullableValueTypeConstraint)
                rules.Add("new()");

            if (rules.Count > 0)
            {
                rules.Sort(StringComparer.Ordinal);
                all.Add((parameter.Type == GenericParameterType.Method ? "!!" : "!") + parameter.Position + " : " + Signatures.Join(rules, " + "));
            }
        }
        return Signatures.Join(all, "; ");
    }
}
