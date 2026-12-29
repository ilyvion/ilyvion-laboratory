// InfixPatch.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

internal enum InfixRole
{
    Prefix,
    Postfix,
    Finalizer,
}

/// <summary>
/// A patch method marked with <see cref="HarmonyInfix"/>.
/// </summary>
internal sealed class InfixPatch
{
    private const string HarmonyPrefix = "HarmonyLib.Harmony";

    /// <summary>The names that give a patch method a role, as in Harmony 3.</summary>
    private static readonly Dictionary<string, InfixRole?> roles = new()
    {
        ["Prefix"] = InfixRole.Prefix,
        ["Postfix"] = InfixRole.Postfix,
        ["Finalizer"] = InfixRole.Finalizer,
        ["InnerPrefix"] = InfixRole.Prefix,
        ["InnerPostfix"] = InfixRole.Postfix,
        ["InnerFinalizer"] = InfixRole.Finalizer,
        ["Transpiler"] = null,
        ["ReversePatch"] = null,
    };

    private readonly HarmonyInfix _declaration;
    private MemberInfo? _member;

    public MethodInfo Method { get; }

    public InfixRole Role { get; }

    public bool FindsStateMachine => _declaration.OuterBody == InfixOuterBody.Auto;

    private InfixPatch(MethodInfo method, HarmonyInfix declaration, InfixRole role)
    {
        Method = method;
        _declaration = declaration;
        Role = role;
    }

    /// <summary>
    /// Whether <paramref name="method"/> is marked with <see cref="HarmonyInfix"/>.
    /// </summary>
    internal static bool IsInfix(MethodInfo method) => DeclarationOf(method) != null;

    private static HarmonyInfix? DeclarationOf(MethodInfo method) =>
        method is DynamicMethod ? null : method.GetCustomAttribute<HarmonyInfix>(inherit: true);

    /// <summary>
    /// The infix patch that <paramref name="method"/> declares, or <see langword="null"/> if it
    /// isn't marked with <see cref="HarmonyInfix"/>. Doesn't look for the operation that it patches,
    /// which can be missing if the patch class has a <c>Prepare</c> method.
    /// </summary>
    /// <exception cref="ArgumentException">The method can't be an infix patch.</exception>
    internal static InfixPatch? From(MethodInfo method)
    {
        if (DeclarationOf(method) is not { } declaration)
        {
            return null;
        }
        var name = method.FullDescription();
        if (method.GetCustomAttributes<HarmonyPatch>(inherit: true).Any())
        {
            throw new ArgumentException(
                $"Infix patch {name} cannot have a HarmonyPatch attribute of its own. Put the patched method's on the class."
            );
        }
        if (
            !method.IsStatic
            || method.IsGenericMethod
            || method.DeclaringType is not { IsGenericType: false }
        )
        {
            throw new ArgumentException(
                $"Infix patch {name} must be a static method that isn't generic, in a class that isn't generic."
            );
        }

        var attributes = method
            .GetCustomAttributes(inherit: true)
            .Select(attribute => attribute.GetType().FullName)
            .ToHashSet();
        var found = roles
            .Where(role => method.Name == role.Key || attributes.Contains(HarmonyPrefix + role.Key))
            .Select(role => role.Value)
            .Distinct()
            .ToList();
        if (found is not [{ } onlyRole])
        {
            throw new ArgumentException(
                $"Infix patch {name} requires exactly one prefix, postfix, or finalizer role."
            );
        }

        var returnType = method.ReturnType;
        var (canReturn, expected) = onlyRole switch
        {
            InfixRole.Prefix => (returnType == typeof(bool), "bool"),
            InfixRole.Finalizer => (typeof(Exception).IsAssignableFrom(returnType), "an Exception"),
            InfixRole.Postfix or _ => (
                method.GetParameters().FirstOrDefault()?.ParameterType == returnType,
                "the type of its first parameter"
            ),
        };
        return canReturn || returnType == typeof(void)
            ? new(method, declaration, onlyRole)
            : throw new ArgumentException($"Infix patch {name} must return void or {expected}.");
    }

    /// <summary>What the patch is applied to, for error messages.</summary>
    internal string Target
    {
        get
        {
            if (_declaration.Kind == InnerTargetKind.Constant)
            {
                return $"constant {_declaration.ConstantValue ?? "null"}";
            }
            var type = _declaration.DeclaringType?.FullDescription() ?? "null";
            return _declaration.MemberName is { } name
                ? $"{_declaration.Kind} {type}.{name}"
                : $"{_declaration.Kind} {type}";
        }
    }

    /// <summary>
    /// Finds the instructions that the patch applies to.
    /// </summary>
    /// <returns>Their indices in <paramref name="instructions"/>.</returns>
    /// <exception cref="ArgumentException">There are none, or a position is wrong.</exception>
    internal IEnumerable<int> FindSites(List<CodeInstruction> instructions)
    {
        Func<CodeInstruction, bool> matches;
        if (_declaration.Kind == InnerTargetKind.Constant)
        {
            var constant = _declaration.ConstantValue;
            if (constant is not (string or int or long or float or double))
            {
                throw new ArgumentException(
                    "A constant must be a string, int, long, float or double."
                );
            }
            matches = instruction =>
                ReadConstant(instruction) is { } value && IsSameConstant(constant, value);
        }
        else
        {
            var member = _member ??= ResolveMember();
            matches = instruction =>
                IsUseOf(instruction.opcode)
                && instruction.operand is MemberInfo used
                && IsSameMember(member, used);
        }

        List<int> sites = [];
        for (var i = 0; i < instructions.Count; i++)
        {
            if (matches(instructions[i]))
            {
                sites.Add(i);
            }
        }
        return Select(sites, _declaration.Positions);
    }

    internal static IEnumerable<int> Select(List<int> sites, int[]? positions) =>
        positions == null ? throw new ArgumentException("Positions must not be null.")
        : sites.Count == 0 ? throw new ArgumentException("The method has no such operation.")
        : positions.Length == 0 ? sites
        : positions
            .Select(position =>
            {
                // As long, since int.MinValue has no positive counterpart.
                var index = position > 0 ? position - 1L : sites.Count + (long)position;
                return position != 0 && index >= 0 && index < sites.Count
                    ? sites[(int)index]
                    : throw new ArgumentException(
                        $"Position {position} is not one of the {sites.Count} matching operations. 1 is the first one and -1 the last one."
                    );
            })
            .Distinct();

    private bool IsUseOf(OpCode opcode) =>
        _declaration.Kind switch
        {
            InnerTargetKind.FieldRead => opcode == OpCodes.Ldfld || opcode == OpCodes.Ldsfld,
            InnerTargetKind.FieldWrite => opcode == OpCodes.Stfld || opcode == OpCodes.Stsfld,
            InnerTargetKind.Constructor => opcode == OpCodes.Newobj,
            InnerTargetKind.Method
            or InnerTargetKind.Getter
            or InnerTargetKind.Setter
            or InnerTargetKind.Constant
            or _ => opcode == OpCodes.Call || opcode == OpCodes.Callvirt,
        };

    private static bool IsSameMember(MemberInfo target, MemberInfo used)
    {
        var isSameDefinition =
            used is not DynamicMethod
            && used.DeclaringType != null
            && target.MetadataToken == used.MetadataToken
            && target.Module == used.Module;
        // A target in an open generic type stands for the member in every version of that type.
        return isSameDefinition
            && (
                target.DeclaringType is { IsGenericTypeDefinition: true }
                || target.DeclaringType == used.DeclaringType
            )
            && (
                target
                    is not MethodInfo
                    {
                        IsGenericMethod: true,
                        IsGenericMethodDefinition: false
                    } closed
                || closed
                    .GetGenericArguments()
                    .SequenceEqual(((MethodInfo)used).GetGenericArguments())
            );
    }

    internal static object? ReadConstant(CodeInstruction instruction)
    {
        var opcode = instruction.opcode;
        var operand = instruction.operand;
        var holdsConstant =
            opcode == OpCodes.Ldstr
            || opcode == OpCodes.Ldc_I4
            || opcode == OpCodes.Ldc_I8
            || opcode == OpCodes.Ldc_R4
            || opcode == OpCodes.Ldc_R8;
        return holdsConstant ? operand
            : opcode == OpCodes.Ldc_I4_S
                ? operand is byte b ? unchecked((sbyte)b)
                    : Convert.ToInt32(operand, CultureInfo.InvariantCulture)
            : opcode.Value >= OpCodes.Ldc_I4_M1.Value && opcode.Value <= OpCodes.Ldc_I4_8.Value
                ? opcode.Value - OpCodes.Ldc_I4_0.Value
            : null;
    }

    private static bool IsSameConstant(object target, object used) =>
        (target, used) switch
        {
            // Compared by their bits, so that 0 and -0 differ, and NaN equals itself.
            (float a, float b) => Enumerable.SequenceEqual(
                BitConverter.GetBytes(a),
                BitConverter.GetBytes(b)
            ),
            (double a, double b) => BitConverter.DoubleToInt64Bits(a)
                == BitConverter.DoubleToInt64Bits(b),
            _ => target.Equals(used),
        };

    private MemberInfo ResolveMember()
    {
        var kind = _declaration.Kind;
        var name = _declaration.MemberName ?? "";
        if (_declaration.DeclaringType is not { } type)
        {
            throw new ArgumentException("The attribute has no declaring type.");
        }
        if (type.ContainsGenericParameters && !type.IsGenericTypeDefinition)
        {
            throw new ArgumentException("The declaring type must not be partially open.");
        }
        if (kind == InnerTargetKind.Constructor != string.IsNullOrEmpty(name))
        {
            throw new ArgumentException(
                kind == InnerTargetKind.Constructor
                    ? "A constructor takes no member name."
                    : "The attribute has no member name."
            );
        }

        var arguments = _declaration.ArgumentTypes;
        if (arguments != null && _declaration.ArgumentVariations is { } variations)
        {
            arguments = new HarmonyPatch(arguments, variations).info.argumentTypes;
        }
        try
        {
            MemberInfo? member = kind switch
            {
                InnerTargetKind.Method => FindMethod(type, name, arguments),
                InnerTargetKind.Getter => FindProperty(type, name, arguments)
                    ?.GetGetMethod(nonPublic: true),
                InnerTargetKind.Setter => FindProperty(type, name, arguments)
                    ?.GetSetMethod(nonPublic: true),
                InnerTargetKind.FieldRead or InnerTargetKind.FieldWrite => arguments
                    is not { Length: > 0 }
                    ? CheckField(AccessTools.Field(type, name), kind)
                    : throw new ArgumentException("A field takes no argument types."),
                InnerTargetKind.Constructor => type.GetConstructor(
                    AccessTools.all & ~BindingFlags.Static,
                    null,
                    arguments ?? [],
                    null
                ),
                InnerTargetKind.Constant or _ => throw new ArgumentException(
                    $"{kind} can't be used with a declaring type."
                ),
            };
            return member
                ?? throw new MissingMemberException(
                    $"There is no {Target}({arguments?.Description()})."
                );
        }
        catch (AmbiguousMatchException e)
        {
            throw new AmbiguousMatchException(
                $"There are several of {Target}. Add the argument types to the attribute.",
                e
            );
        }
    }

    private static MethodInfo? FindMethod(Type type, string name, Type[]? arguments) =>
        AccessTools.FindIncludingBaseTypes(
            type,
            t =>
                arguments == null
                    ? t.GetMethod(name, AccessTools.all)
                    : t.GetMethod(name, AccessTools.all, null, arguments, null)
        );

    private static PropertyInfo? FindProperty(Type type, string name, Type[]? arguments) =>
        AccessTools.FindIncludingBaseTypes(
            type,
            t =>
                arguments == null
                    ? t.GetProperty(name, AccessTools.all)
                    : t.GetProperty(name, AccessTools.all, null, null, arguments, null)
        );

    private static FieldInfo? CheckField(FieldInfo? field, InnerTargetKind kind) =>
        field is { IsLiteral: true }
            ? throw new ArgumentException(
                "A const field isn't read when the game runs. Patch its value as a constant."
            )
        : field is { IsInitOnly: true } && kind == InnerTargetKind.FieldWrite
            ? throw new ArgumentException("Writes to readonly fields can't be patched.")
        : field is { IsStatic: false, DeclaringType.IsValueType: true }
            ? throw new ArgumentException("Instance fields of structs can't be patched.")
        : field;
}
#endif
