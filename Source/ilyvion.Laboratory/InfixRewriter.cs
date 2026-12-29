// InfixRewriter.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

/// <summary>
/// Puts calls to infix patches around the operations in a method that they patch, the way Harmony 3
/// does.
/// </summary>
internal sealed class InfixRewriter
{
    /// <summary>
    /// The generated methods, which nothing else keeps alive while patched methods call them.
    /// </summary>
    private static readonly List<DynamicMethod> helpers = [];

    private readonly MethodBase _original;
    private readonly ILGenerator _generator;
    private readonly InfixScope _outer;
    private readonly IList<LocalVariableInfo> _originalLocals;
    private readonly Dictionary<int, InfixStorage> _usedOriginalLocals = [];
    private readonly Dictionary<(Type? Class, string Name), InfixStorage> _sharedLocals = [];

    private InfixRewriter(MethodBase original, ILGenerator generator)
    {
        _original = original;
        _generator = generator;
        _outer = InfixScope.Of(original);
        _originalLocals = original.GetMethodBody()?.LocalVariables ?? [];
    }

    /// <summary>
    /// Applies infix patches to a method.
    /// </summary>
    /// <param name="original">The method that is patched.</param>
    /// <param name="generator">The generator of the method that replaces it.</param>
    /// <param name="source">Its instructions.</param>
    /// <param name="patches">The patches, in the order in which those of the same role run.</param>
    internal static List<CodeInstruction> Rewrite(
        MethodBase original,
        ILGenerator generator,
        IEnumerable<CodeInstruction> source,
        IEnumerable<InfixPatch> patches
    ) => new InfixRewriter(original, generator).Rewrite([.. source], patches);

    private List<CodeInstruction> Rewrite(
        List<CodeInstruction> instructions,
        IEnumerable<InfixPatch> patches
    )
    {
        SortedDictionary<int, List<InfixPatch>> sites = [];
        foreach (var patch in patches)
        {
            try
            {
                foreach (var index in patch.FindSites(instructions))
                {
                    if (!sites.TryGetValue(index, out var atSite))
                    {
                        sites[index] = atSite = [];
                    }
                    atSite.Add(patch);
                }
            }
            catch (Exception e)
            {
                throw Failure(patch.Target, [patch], e);
            }
        }

        var branchTargets = instructions
            .SelectMany(instruction =>
                instruction.operand switch
                {
                    Label label => [label],
                    Label[] labels => labels,
                    _ => Enumerable.Empty<Label>(),
                }
            )
            .ToHashSet();
        List<CodeInstruction> result = [];
        var next = 0;
        foreach (var (index, atSite) in sites.Select(site => (site.Key, site.Value)))
        {
            var start = index;
            while (start > 0 && instructions[start - 1].opcode.OpCodeType == OpCodeType.Prefix)
            {
                start--;
            }
            result.AddRange(instructions.GetRange(next, start - next));
            var operation = instructions.GetRange(start, index - start + 1);
            try
            {
                CheckBoundaries(operation, branchTargets);
                var codes = ReplaceOperation(operation, atSite);
                foreach (var instruction in operation)
                {
                    codes[0].labels.AddRange(instruction.labels);
                    foreach (var block in instruction.blocks)
                    {
                        var isEnd = block.blockType == ExceptionBlockType.EndExceptionBlock;
                        codes[isEnd ? codes.Count - 1 : 0].blocks.Add(block);
                    }
                }
                result.AddRange(codes);
            }
            catch (Exception e)
            {
                throw Failure($"{instructions[index]}", atSite, e);
            }
            next = index + 1;
        }
        result.AddRange(instructions.GetRange(next, instructions.Count - next));
        result.InsertRange(0, _sharedLocals.Values.SelectMany(local => local.SetToDefault()));
        return result;
    }

    private InvalidOperationException Failure(
        string target,
        IEnumerable<InfixPatch> patches,
        Exception e
    ) =>
        new(
            $"Could not patch {target} in {_original.FullDescription()} with "
                + $"{string.Join(", ", patches.Select(p => p.Method.FullDescription()))}: {e.Message}",
            e
        );

    private static void CheckBoundaries(
        List<CodeInstruction> operation,
        HashSet<Label> branchTargets
    )
    {
        var afterFirst = operation.Skip(1).ToList();
        if (
            afterFirst.Exists(i =>
                i.labels.Exists(branchTargets.Contains)
                || i.blocks.Exists(b => b.blockType != ExceptionBlockType.EndExceptionBlock)
            )
            || (
                afterFirst.Count > 0
                && operation[0]
                    .blocks.Exists(b => b.blockType == ExceptionBlockType.EndExceptionBlock)
            )
        )
        {
            throw new ArgumentException("A branch or exception block splits the operation.");
        }
    }

    private List<CodeInstruction> ReplaceOperation(
        List<CodeInstruction> operation,
        List<InfixPatch> patches
    )
    {
        var signature = InfixOperation.Of(operation);
        if (patches.TrueForAll(patch => patch.Role != InfixRole.Finalizer))
        {
            return new InfixSite(this, _generator, signature, _outer, patches, null).Emit(
                loadsFromStack: true
            );
        }

        // An exception block needs an empty evaluation stack, which only a method of its own has.
        if (signature.ReturnType.IsByRef)
        {
            throw new NotSupportedException(
                "A finalizer can't patch an operation that returns by reference on this RimWorld version."
            );
        }
        List<Type> types =
        [
            .. signature.ReceiverType is { } receiver ? [receiver] : Array.Empty<Type>(),
            .. signature.ParameterTypes,
        ];
        Dictionary<InfixStorage, InfixStorage> passed = [];
        List<CodeInstruction> codes = [new(OpCodes.Nop)];
        var finder = new InfixSite(this, _generator, signature, _outer, patches, null);
        foreach (var storage in finder.FindUsedOuterStorage())
        {
            passed[storage] = InfixStorage.Argument(storage.ReferenceType, types.Count);
            types.Add(storage.ReferenceType);
            codes.Add(storage.LoadReference());
        }

        DynamicMethod helper = new(
            $"{_original.Name}_Infix",
            signature.ReturnType,
            [.. types],
            typeof(InfixRewriter).Module,
            skipVisibility: true
        );
        var generator = helper.GetILGenerator();
        var body = new InfixSite(this, generator, signature, _outer, patches, passed).Emit(
            loadsFromStack: false
        );
        foreach (var instruction in body)
        {
            Emit(generator, instruction);
        }
        generator.Emit(OpCodes.Ret);
        lock (helpers)
        {
            helpers.Add(helper);
        }
        codes.Add(new(OpCodes.Call, helper));
        codes.Add(new(OpCodes.Nop));
        return codes;
    }

    /// <summary>
    /// The variable of the patched method that a parameter named <paramref name="name"/> refers to.
    /// </summary>
    internal InfixStorage GetOuterLocal(InfixPatch patch, string name, Type type)
    {
        var id = name["__var_".Length..];
        if (id.Length == 0)
        {
            throw new ArgumentException($"{name} needs a name or an index after it.");
        }
        if (id.All(char.IsDigit))
        {
            if (
                !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                || index >= _originalLocals.Count
            )
            {
                throw new ArgumentException($"The patched method has no local variable {id}.");
            }
            if (!_usedOriginalLocals.TryGetValue(index, out var original))
            {
                original = InfixStorage.Local(_originalLocals[index].LocalType, index);
                _usedOriginalLocals[index] = original;
            }
            return original;
        }
        var key = (patch.Method.DeclaringType, name);
        if (!_sharedLocals.TryGetValue(key, out var shared))
        {
            shared = InfixStorage.Local(_generator.DeclareLocal(type));
            _sharedLocals[key] = shared;
        }
        return shared.ValueType == type
            ? shared
            : throw new ArgumentException(
                $"{name} has the types {shared.ValueType.FullDescription()} and {type.FullDescription()} in the same class."
            );
    }

    private static void Emit(ILGenerator generator, CodeInstruction instruction)
    {
        foreach (var label in instruction.labels)
        {
            generator.MarkLabel(label);
        }
        foreach (var block in instruction.blocks)
        {
            if (block.blockType == ExceptionBlockType.BeginExceptionBlock)
            {
                _ = generator.BeginExceptionBlock();
            }
            else if (block.blockType == ExceptionBlockType.BeginCatchBlock)
            {
                generator.BeginCatchBlock(block.catchType);
            }
        }

        var opcode = instruction.opcode;
        switch (instruction.operand)
        {
            case null:
                generator.Emit(opcode);
                break;
            case LocalBuilder local:
                generator.Emit(opcode, local);
                break;
            case Label label:
                generator.Emit(opcode, label);
                break;
            case MethodInfo method:
                generator.Emit(opcode, method);
                break;
            case ConstructorInfo constructor:
                generator.Emit(opcode, constructor);
                break;
            case FieldInfo field:
                generator.Emit(opcode, field);
                break;
            case Type type:
                generator.Emit(opcode, type);
                break;
            case string text:
                generator.Emit(opcode, text);
                break;
            case long number:
                generator.Emit(opcode, number);
                break;
            case float number:
                generator.Emit(opcode, number);
                break;
            case double number:
                generator.Emit(opcode, number);
                break;
            case var number:
                var value = Convert.ToInt32(number, CultureInfo.InvariantCulture);
                if (opcode.OperandType == OperandType.InlineVar)
                {
                    generator.Emit(opcode, (short)value);
                }
                else if (opcode.OperandType == OperandType.ShortInlineI)
                {
                    generator.Emit(opcode, unchecked((byte)value));
                }
                else
                {
                    generator.Emit(opcode, value);
                }
                break;
        }

        if (instruction.blocks.Exists(b => b.blockType == ExceptionBlockType.EndExceptionBlock))
        {
            generator.EndExceptionBlock();
        }
    }
}

/// <summary>
/// An operation inside a method.
/// </summary>
/// <param name="Instructions">The operation's instruction, after any prefixes that it has.</param>
/// <param name="Member">The method, constructor or field, or null for a constant.</param>
/// <param name="DeclaringType">The type of the object, or the one that declares the member.</param>
/// <param name="ReceiverType">
/// The type on the evaluation stack of the object that the operation is done on, if any.
/// </param>
/// <param name="ParameterNames">The names of the other values that it takes.</param>
/// <param name="ParameterTypes">The types of the other values that it takes.</param>
/// <param name="ReturnType">The type of its result, or <see cref="void"/>.</param>
internal sealed record InfixOperation(
    List<CodeInstruction> Instructions,
    MemberInfo? Member,
    Type? DeclaringType,
    Type? ReceiverType,
    string[] ParameterNames,
    Type[] ParameterTypes,
    Type ReturnType
)
{
    internal static InfixOperation Of(List<CodeInstruction> instructions)
    {
        var opcode = instructions[^1].opcode;
        var prefixes = instructions.GetRange(0, instructions.Count - 1);
        var result = instructions[^1].operand switch
        {
            MethodBase method => OfMethod(instructions, opcode, prefixes, method),
            FieldInfo field => OfField(instructions, opcode, prefixes, field),
            _ => new(
                instructions,
                null,
                null,
                null,
                [],
                [],
                InfixPatch.ReadConstant(instructions[^1])?.GetType()
                    ?? throw new ArgumentException("The operation isn't a constant.")
            ),
        };
        var isOpen =
            new[] { result.DeclaringType, result.ReceiverType, result.ReturnType }
                .Concat(result.ParameterTypes)
                .Any(type => type is { ContainsGenericParameters: true })
            || result.Member is MethodBase { ContainsGenericParameters: true };
        return isOpen
            ? throw new ArgumentException("The operation depends on an open generic type.")
            : result;
    }

    private static InfixOperation OfMethod(
        List<CodeInstruction> instructions,
        OpCode opcode,
        List<CodeInstruction> prefixes,
        MethodBase method
    )
    {
        if ((method.CallingConvention & CallingConventions.VarArgs) != 0)
        {
            throw new ArgumentException("Methods with variable arguments can't be patched.");
        }
        var type = method.DeclaringType;
        var isNew = opcode == OpCodes.Newobj;
        var receiver =
            isNew || method.IsStatic || type == null ? null
            : type.IsValueType ? type.MakeByRefType()
            : type;
        if (prefixes.Count > 0)
        {
            if (
                receiver == null
                || opcode != OpCodes.Callvirt
                || prefixes is not [{ operand: Type constrainedTo } prefix]
                || prefix.opcode != OpCodes.Constrained
            )
            {
                throw new ArgumentException("Tail calls can't be patched.");
            }
            type = constrainedTo;
            receiver = constrainedTo.MakeByRefType();
        }
        var parameters = method.GetParameters();
        return new(
            instructions,
            method,
            type,
            receiver,
            [.. parameters.Select(p => p.Name)],
            [.. parameters.Select(p => p.ParameterType)],
            isNew ? method.DeclaringType : AccessTools.GetReturnedType(method)
        );
    }

    private static InfixOperation OfField(
        List<CodeInstruction> instructions,
        OpCode opcode,
        List<CodeInstruction> prefixes,
        FieldInfo field
    )
    {
        if (
            prefixes.Exists(p => p.opcode != OpCodes.Volatile && p.opcode != OpCodes.Unaligned)
            || field.IsStatic != (opcode == OpCodes.Ldsfld || opcode == OpCodes.Stsfld)
        )
        {
            throw new ArgumentException("The field access isn't supported.");
        }
        var isWrite = opcode == OpCodes.Stfld || opcode == OpCodes.Stsfld;
        return new(
            instructions,
            field,
            field.DeclaringType,
            field.IsStatic ? null : field.DeclaringType,
            isWrite ? ["value"] : [],
            isWrite ? [field.FieldType] : [],
            isWrite ? typeof(void) : field.FieldType
        );
    }
}
#endif
