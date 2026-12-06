using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace Kiln.Tools.ApiDiff;

/// <summary>
/// Takes an assembly that was compiled against one build of a library and binds everything it uses
/// to another build, the way the runtime will: type references, member references, attribute
/// arguments set by name, and virtual methods it overrides.
/// </summary>
internal sealed class ReferenceCheck
{
    public int Types, Members, NamedArguments, Overrides, Unverifiable;
    public readonly List<string> Failures = new List<string>();
    public readonly List<string> Bound = new List<string>();

    private readonly string _target;

    private ReferenceCheck(string target) => _target = target;

    /// <param name="consumer">Read through a resolver that answers <paramref name="target"/> with the build under test.</param>
    internal static ReferenceCheck Run(AssemblyDefinition consumer, string target)
    {
        var check = new ReferenceCheck(target);
        var module = consumer.MainModule;

        foreach (var type in module.GetTypeReferences())
            if (check.IsTarget(type))
                check.CheckType(type);

        foreach (var member in module.GetMemberReferences())
        {
            var owner = member.DeclaringType?.GetElementType();
            if (owner != null && check.IsTarget(owner))
                check.CheckMember(member, owner);
        }

        check.CheckAttributes(consumer, consumer.Name.Name);
        check.CheckAttributes(module, module.Name);
        foreach (var type in AllTypes(module.Types))
        {
            check.CheckAttributes(type, type.FullName);
            foreach (var method in type.Methods)
            {
                check.CheckAttributes(method, type.FullName + "::" + method.Name);
                foreach (var parameter in method.Parameters)
                    check.CheckAttributes(parameter, type.FullName + "::" + method.Name);
                check.CheckOverride(type, method);
            }
            foreach (var field in type.Fields)
                check.CheckAttributes(field, type.FullName + "::" + field.Name);
            foreach (var property in type.Properties)
                check.CheckAttributes(property, type.FullName + "::" + property.Name);
        }

        return check;
    }

    private static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
    {
        foreach (var type in types)
        {
            yield return type;
            foreach (var nested in AllTypes(type.NestedTypes))
                yield return nested;
        }
    }

    private bool IsTarget(TypeReference type)
    {
        while (type.DeclaringType != null)
            type = type.DeclaringType;
        return type.Scope is AssemblyNameReference reference && reference.Name == _target;
    }

    private static bool IsVisible(TypeDefinition type)
    {
        if (type.IsNested)
            return (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly) && IsVisible(type.DeclaringType);
        return type.IsPublic;
    }

    private static TypeDefinition TryResolve(TypeReference type)
    {
        try
        {
            return type?.Resolve();
        }
        catch (AssemblyResolutionException)
        {
            return null;
        }
    }

    private TypeDefinition CheckType(TypeReference type)
    {
        Types++;
        var definition = TryResolve(type);
        if (definition == null)
        {
            Failures.Add("type " + type.FullName + " does not exist");
            return null;
        }
        if (!IsVisible(definition))
        {
            Failures.Add("type " + type.FullName + " exists but is not public");
            return null;
        }

        Bound.Add("T " + type.FullName + Via(definition));
        return definition;
    }

    private string Via(TypeDefinition definition)
    {
        var home = definition.Module.Assembly.Name.Name;
        return home == _target ? "" : "   (forwarded to " + home + ")";
    }

    private void CheckMember(MemberReference member, TypeReference owner)
    {
        Members++;
        var type = TryResolve(owner);
        if (type == null)
        {
            Failures.Add("member " + owner.FullName + "::" + member.Name + " cannot bind: its type does not exist");
            return;
        }

        if (member is MethodReference method)
        {
            var wanted = Signatures.Method(method);
            MethodDefinition sameNameDifferentShape = null;

            // The runtime looks on the named type first and then up through its bases.
            for (var current = type; current != null; current = TryResolve(current.BaseType))
            {
                foreach (var candidate in current.Methods)
                {
                    if (candidate.Name != method.Name)
                        continue;
                    if (Signatures.Method(candidate) != wanted || candidate.HasThis != method.HasThis)
                    {
                        sameNameDifferentShape ??= candidate;
                        continue;
                    }

                    if (!(candidate.IsPublic || candidate.IsFamily || candidate.IsFamilyOrAssembly))
                    {
                        Failures.Add("method " + owner.FullName + "::" + wanted + " exists but is not accessible");
                        return;
                    }

                    Bound.Add("M " + owner.FullName + "::" + (method.HasThis ? "" : "static ") + wanted);
                    return;
                }
            }

            Failures.Add("method " + owner.FullName + "::" + (method.HasThis ? "" : "static ") + wanted + " does not exist"
                + (sameNameDifferentShape == null ? "" : " (closest: " + (sameNameDifferentShape.HasThis ? "" : "static ") + Signatures.Method(sameNameDifferentShape) + ")"));
            return;
        }

        if (member is FieldReference field)
        {
            var wanted = Signatures.Field(field);
            for (var current = type; current != null; current = TryResolve(current.BaseType))
            {
                foreach (var candidate in current.Fields)
                {
                    if (candidate.Name != field.Name || Signatures.Field(candidate) != wanted)
                        continue;

                    if (!(candidate.IsPublic || candidate.IsFamily || candidate.IsFamilyOrAssembly))
                    {
                        Failures.Add("field " + owner.FullName + "::" + wanted + " exists but is not accessible");
                        return;
                    }

                    Bound.Add("F " + owner.FullName + "::" + wanted);
                    return;
                }
            }

            Failures.Add("field " + owner.FullName + "::" + wanted + " does not exist");
        }
    }

    // Named attribute arguments are stored as text, not as member references, so nothing else catches them.
    private void CheckAttributes(ICustomAttributeProvider holder, string where)
    {
        if (!holder.HasCustomAttributes)
            return;

        foreach (var attribute in holder.CustomAttributes)
        {
            if (!IsTarget(attribute.AttributeType.GetElementType()))
                continue;

            var type = TryResolve(attribute.AttributeType);
            if (type == null)
                continue; // already reported as a missing type

            foreach (var named in attribute.Properties)
            {
                NamedArguments++;
                var found = false;
                for (var current = type; current != null && !found; current = TryResolve(current.BaseType))
                    found = current.Properties.Any(p => p.Name == named.Name && p.SetMethod != null && p.SetMethod.IsPublic
                        && Signatures.Type(p.PropertyType) == Signatures.Type(named.Argument.Type));

                if (found)
                    Bound.Add("A " + type.FullName + " { " + named.Name + " = ... }   on " + where);
                else
                    Failures.Add("attribute " + type.FullName + " on " + where + " sets property " + named.Name + ", which does not exist or cannot be set");
            }

            foreach (var named in attribute.Fields)
            {
                NamedArguments++;
                var found = false;
                for (var current = type; current != null && !found; current = TryResolve(current.BaseType))
                    found = current.Fields.Any(f => f.Name == named.Name && f.IsPublic
                        && Signatures.Type(f.FieldType) == Signatures.Type(named.Argument.Type));

                if (found)
                    Bound.Add("A " + type.FullName + " { " + named.Name + " = ... }   on " + where);
                else
                    Failures.Add("attribute " + type.FullName + " on " + where + " sets field " + named.Name + ", which does not exist");
            }
        }
    }

    // An override binds by name and signature when the type loads. If the base method has gone, or is no
    // longer virtual, the mod still loads but its method is never called - the quietest way to break one.
    private void CheckOverride(TypeDefinition type, MethodDefinition method)
    {
        if (!method.IsVirtual || method.IsNewSlot || method.IsStatic)
            return;

        var wanted = Signatures.Method(method);
        var passedThroughTarget = false;
        var baseReference = type.BaseType;

        while (baseReference != null)
        {
            var current = TryResolve(baseReference);
            if (current == null)
            {
                if (passedThroughTarget)
                    Unverifiable++;
                return;
            }

            var inTarget = current.Module.Assembly.Name.Name == _target || IsTarget(baseReference.GetElementType());
            passedThroughTarget |= inTarget;

            // Through a generic base the parameter types are written in terms of its own type parameters;
            // name and arity are as far as a textual comparison can go there.
            var generic = baseReference is GenericInstanceType;
            foreach (var candidate in current.Methods)
            {
                if (candidate.Name != method.Name || !candidate.IsVirtual)
                    continue;
                var same = generic
                    ? candidate.Parameters.Count == method.Parameters.Count
                    : Signatures.Method(candidate) == wanted;
                if (!same)
                    continue;

                if (inTarget)
                {
                    Overrides++;
                    Bound.Add("O " + type.FullName + "::" + method.Name + " overrides " + current.FullName + "::" + Signatures.Method(candidate));
                }
                return;
            }

            baseReference = current.BaseType;
        }

        if (passedThroughTarget)
        {
            Overrides++;
            Failures.Add("override " + type.FullName + "::" + wanted + " has no virtual method to override in its base classes");
        }
    }
}
