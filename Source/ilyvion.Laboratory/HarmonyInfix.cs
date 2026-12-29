// HarmonyInfix.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
// The types have to look the same as in Harmony 3.
#pragma warning disable CA1019 // Define accessors for attribute arguments
#pragma warning disable CA1710 // Identifiers should have correct suffix
#pragma warning disable CA1819 // Properties should not return arrays
namespace HarmonyLib;

/// <summary>
/// Harmony 3's <c>HarmonyInfix</c>, for RimWorld 1.6 and earlier, whose Harmony doesn't have it.
/// Makes a prefix, postfix or finalizer run around an operation inside the patched method, such as
/// a call it makes, and not around the whole method. On RimWorld 1.7 Harmony applies such patches
/// itself; on earlier versions ilyvion's Laboratory does.
/// </summary>
/// <remarks>
/// <para>
/// The patched method goes in a <see cref="HarmonyPatch"/> attribute on the class. The parameters of
/// the patch, such as <c>__instance</c>, <c>__result</c> and those with the names of the original's
/// parameters, refer to the operation. With <see cref="HarmonyOuter"/> they refer to the patched
/// method.
/// </para>
/// <para>
/// These parts of Harmony 3 don't work on RimWorld 1.6 and earlier, and throw an exception when the
/// patch is applied: <c>__resultRef</c>, <c>__state</c> with <see cref="HarmonyOuter"/>, delegate
/// parameters, changing or skipping an operation that returns by reference, and
/// <see cref="InfixOuterBody.Auto"/> in a class with a <c>TargetMethod</c> or <c>TargetMethods</c>
/// method. Harmony itself lists infix patches as transpilers there.
/// </para>
/// </remarks>
[ilyvion.Laboratory.SinceVersion(0, 39, 0)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyInfix : HarmonyAttribute
{
    /// <summary>
    /// A method type that no Harmony version knows, so that the patch fails to apply, and doesn't
    /// become a patch of the whole method, where nothing handles this attribute.
    /// </summary>
    internal const MethodType Marker = (MethodType)int.MinValue;

    internal Type? DeclaringType { get; }

    internal string? MemberName { get; }

    internal InnerTargetKind Kind { get; }

    internal Type[]? ArgumentTypes { get; }

    internal ArgumentType[]? ArgumentVariations { get; }

    internal object? ConstantValue { get; }

    /// <summary>
    /// Which of the matching operations to patch, in the order they have in the method's code. 1 is
    /// the first one, and -1 the last one. Empty, the default, patches all of them.
    /// </summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public int[] Positions { get; set; } = [];

    /// <summary>
    /// Whether the operation is in the body of the patched method itself, or, if that method is an
    /// iterator or async method, in the code that the compiler moved to its state machine.
    /// </summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public InfixOuterBody OuterBody
    {
        get;
        set =>
            field = value is InfixOuterBody.Declared or InfixOuterBody.Auto
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Patches calls of a method that has no overloads.</summary>
    /// <param name="declaringType">The type that declares the method.</param>
    /// <param name="methodName">The method's name.</param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(Type declaringType, string methodName)
        : this(InnerTargetKind.Method, declaringType, methodName, null, null, null) { }

    /// <summary>Patches calls of a method.</summary>
    /// <param name="declaringType">The type that declares the method.</param>
    /// <param name="methodName">The method's name.</param>
    /// <param name="argumentTypes">The types of the method's parameters.</param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(Type declaringType, string methodName, params Type[] argumentTypes)
        : this(InnerTargetKind.Method, declaringType, methodName, argumentTypes, null, null) { }

    /// <summary>
    /// Patches calls of a method that has parameters passed by reference.
    /// </summary>
    /// <param name="declaringType">The type that declares the method.</param>
    /// <param name="methodName">The method's name.</param>
    /// <param name="argumentTypes">The types of the method's parameters.</param>
    /// <param name="argumentVariations">How each parameter is passed.</param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(
        Type declaringType,
        string methodName,
        Type[] argumentTypes,
        ArgumentType[] argumentVariations
    )
        : this(
            InnerTargetKind.Method,
            declaringType,
            methodName,
            argumentTypes,
            argumentVariations,
            null
        ) { }

    /// <summary>Patches uses of a method, property or field.</summary>
    /// <param name="declaringType">The type that declares the member.</param>
    /// <param name="memberName">The member's name.</param>
    /// <param name="kind">The kind of use.</param>
    /// <param name="argumentTypes">
    /// The types of the method's or indexer's parameters. Must be empty for a field.
    /// </param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(
        Type declaringType,
        string memberName,
        InnerTargetKind kind,
        params Type[] argumentTypes
    )
        : this(kind, declaringType, memberName, argumentTypes, null, null) { }

    /// <summary>Patches the creation of objects with a constructor.</summary>
    /// <param name="declaringType">The type of the objects.</param>
    /// <param name="kind"><see cref="InnerTargetKind.Constructor"/>.</param>
    /// <param name="argumentTypes">The types of the constructor's parameters.</param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(Type declaringType, InnerTargetKind kind, params Type[] argumentTypes)
        : this(kind, declaringType, null, argumentTypes, null, null) { }

    /// <summary>Patches uses of a constant.</summary>
    /// <param name="constant">
    /// The value, a <see cref="string"/>, <see cref="int"/>, <see cref="long"/>,
    /// <see cref="float"/> or <see cref="double"/>.
    /// </param>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public HarmonyInfix(object constant)
        : this(InnerTargetKind.Constant, null, null, null, null, constant) { }

    private HarmonyInfix(
        InnerTargetKind kind,
        Type? declaringType,
        string? memberName,
        Type[]? argumentTypes,
        ArgumentType[]? argumentVariations,
        object? constantValue
    )
    {
        info.methodType = Marker;
        DeclaringType = declaringType;
        MemberName = memberName;
        Kind = kind;
        ArgumentTypes = argumentTypes;
        ArgumentVariations = argumentVariations;
        ConstantValue = constantValue;
    }
}

/// <summary>
/// The kind of operation that a <see cref="HarmonyInfix"/> patches.
/// </summary>
[ilyvion.Laboratory.SinceVersion(0, 39, 0)]
public enum InnerTargetKind
{
    /// <summary>A call of a method.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Method,

    /// <summary>A read of a property.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Getter,

    /// <summary>A write to a property.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Setter,

    /// <summary>A read of a field. Doesn't include taking its address.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    FieldRead,

    /// <summary>
    /// A write to a field. The patch gets the new value in a parameter named <c>value</c>.
    /// </summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    FieldWrite,

    /// <summary>The creation of an object.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Constructor,

    /// <summary>A use of a constant.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Constant,
}

/// <summary>
/// The code in which a <see cref="HarmonyInfix"/> looks for the operation.
/// </summary>
[ilyvion.Laboratory.SinceVersion(0, 39, 0)]
public enum InfixOuterBody
{
    /// <summary>The body of the method that the patch names.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Declared,

    /// <summary>
    /// The state machine of the method that the patch names if it is an iterator or async method,
    /// and otherwise its body.
    /// </summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    Auto,
}

/// <summary>
/// Harmony 3's <c>HarmonyOuter</c>, for RimWorld 1.6 and earlier. Makes a parameter of a
/// <see cref="HarmonyInfix"/> refer to the patched method, and not to the operation inside it.
/// </summary>
/// <remarks>
/// With this attribute, a parameter named <c>__var_0</c>, <c>__var_1</c> and so on is the local
/// variable of the patched method with that index, and one named <c>__var_</c> and any other name is
/// a variable that the infix patches of the same class share during a call of the patched method.
/// </remarks>
[ilyvion.Laboratory.SinceVersion(0, 39, 0)]
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class HarmonyOuter : Attribute;

/// <summary>
/// Harmony 3's <c>HarmonyInline</c>, for RimWorld 1.6 and earlier, where it has no effect. On RimWorld
/// 1.7 it asks Harmony to copy the code of a <see cref="HarmonyInfix"/> into the patched method, which
/// makes it faster.
/// </summary>
/// <param name="enabled">Whether to copy the code.</param>
[method: ilyvion.Laboratory.SinceVersion(0, 39, 0)]
[ilyvion.Laboratory.SinceVersion(0, 39, 0)]
[AttributeUsage(AttributeTargets.Method)]
public sealed class HarmonyInline(bool enabled = true) : Attribute
{
    /// <summary>Whether to copy the code.</summary>
    [ilyvion.Laboratory.SinceVersion(0, 39, 0)]
    public bool Enabled { get; } = enabled;
}
#endif
