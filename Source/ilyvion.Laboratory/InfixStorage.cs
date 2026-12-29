// InfixStorage.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

/// <summary>
/// A local variable or argument that an infix patch can read and write. If its type is a reference,
/// it stands for what that refers to.
/// </summary>
internal sealed class InfixStorage
{
    private readonly OpCode _load;
    private readonly OpCode _loadAddress;
    private readonly OpCode _store;
    private readonly object _operand;

    private readonly Type _type;

    /// <summary>The type of the value.</summary>
    public Type ValueType { get; }

    /// <summary>The type of what <see cref="LoadReference"/> loads.</summary>
    public Type ReferenceType => _type.IsByRef ? _type : _type.MakeByRefType();

    public bool HoldsReference => _type.IsByRef;

    private InfixStorage(Type type, OpCode load, OpCode loadAddress, OpCode store, object operand)
    {
        _type = type;
        ValueType = type.IsByRef ? type.GetElementType() : type;
        _load = load;
        _loadAddress = loadAddress;
        _store = store;
        _operand = operand;
    }

    internal static InfixStorage Local(LocalBuilder local) => Local(local.LocalType, local);

    internal static InfixStorage Local(Type type, object localOrIndex) =>
        new(type, OpCodes.Ldloc, OpCodes.Ldloca, OpCodes.Stloc, localOrIndex);

    internal static InfixStorage Argument(Type type, int index) =>
        new(type, OpCodes.Ldarg, OpCodes.Ldarga, OpCodes.Starg, index);

    /// <summary>Loads what is stored, which can be a reference.</summary>
    internal CodeInstruction Load() => new(_load, _operand);

    /// <summary>Stores what <see cref="Load"/> loads.</summary>
    internal CodeInstruction Store() => new(_store, _operand);

    internal CodeInstruction LoadReference() =>
        new(HoldsReference ? _load : _loadAddress, _operand);

    internal IEnumerable<CodeInstruction> LoadValue()
    {
        yield return Load();
        if (HoldsReference)
        {
            yield return new(OpCodes.Ldobj, ValueType);
        }
    }

    /// <summary>
    /// Stores the value that <paramref name="value"/> loads.
    /// </summary>
    internal IEnumerable<CodeInstruction> StoreValue(params CodeInstruction[] value) =>
        HoldsReference ? [Load(), .. value, new(OpCodes.Stobj, ValueType)] : [.. value, Store()];

    internal IEnumerable<CodeInstruction> SetToDefault() =>
        [LoadReference(), new(OpCodes.Initobj, ValueType)];
}

/// <summary>
/// What the parameters of an infix patch can refer to: the operation that it patches, or the method
/// that the operation is in.
/// </summary>
/// <param name="member">The method, constructor or field, or null for a constant.</param>
/// <param name="description">What it is, for error messages.</param>
/// <param name="declaringType">The type whose fields the patch can access.</param>
/// <param name="receiver">The object, or null if there is none.</param>
/// <param name="parameterNames">The names of the parameters.</param>
/// <param name="arguments">The arguments.</param>
internal sealed class InfixScope(
    MemberInfo? member,
    string description,
    Type? declaringType,
    InfixStorage? receiver,
    string[] parameterNames,
    InfixStorage[] arguments
)
{
    public MemberInfo? Member { get; } = member;
    public string Description { get; } = description;
    public Type? DeclaringType { get; } = declaringType;
    public InfixStorage? Receiver { get; } = receiver;
    public string[] ParameterNames { get; } = parameterNames;
    public InfixStorage[] Arguments { get; } = arguments;

    /// <summary>
    /// The method that is patched.
    /// </summary>
    internal static InfixScope Of(MethodBase method)
    {
        var type = method.DeclaringType;
        var offset = method.IsStatic ? 0 : 1;
        var parameters = method.GetParameters();
        return new(
            method,
            method.FullDescription(),
            type,
            method.IsStatic || type == null
                ? null
                : InfixStorage.Argument(type.IsValueType ? type.MakeByRefType() : type, 0),
            [.. parameters.Select(p => p.Name)],
            [.. parameters.Select((p, i) => InfixStorage.Argument(p.ParameterType, i + offset))]
        );
    }
}
#endif
