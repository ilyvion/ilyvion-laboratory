// CodeInstructionsExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ilyvion.Laboratory.UnitTests;

public sealed class CodeInstructionsExtensionsTests
{
    private readonly record struct Pair(float X, float Y);

    private readonly record struct Triple(float X, float Y, float Z);

    private static readonly ConstructorInfo TripleConstructor =
        typeof(Triple).GetConstructor([typeof(float), typeof(float), typeof(float)])
        ?? throw new MissingMethodException(nameof(Triple), ".ctor");

    private static readonly ConstructorInfo PairConstructor =
        typeof(Pair).GetConstructor([typeof(float), typeof(float)])
        ?? throw new MissingMethodException(nameof(Pair), ".ctor");

    private static readonly ConstructorInfo ListConstructor =
        typeof(List<int>).GetConstructor(Type.EmptyTypes)
        ?? throw new MissingMethodException("List<int>", ".ctor");

    private static readonly MethodInfo ToStringMethod =
        typeof(object).GetMethod(nameof(ToString))
        ?? throw new MissingMethodException("object", nameof(ToString));

    [Fact]
    public static void CallsConstructorMatchesCallAndNewobjOfThatConstructor()
    {
        Assert.True(
            new CodeInstruction(OpCodes.Call, TripleConstructor).CallsConstructor(TripleConstructor)
        );
        Assert.True(
            new CodeInstruction(OpCodes.Newobj, ListConstructor).CallsConstructor(ListConstructor)
        );
    }

    [Fact]
    public static void CallsConstructorRejectsOtherConstructorsOpcodesAndOperands()
    {
        Assert.False(
            new CodeInstruction(OpCodes.Call, PairConstructor).CallsConstructor(TripleConstructor)
        );
        Assert.False(
            new CodeInstruction(OpCodes.Ldtoken, TripleConstructor).CallsConstructor(
                TripleConstructor
            )
        );
        Assert.False(
            new CodeInstruction(OpCodes.Call, ToStringMethod).CallsConstructor(TripleConstructor)
        );
    }

    [Fact]
    public static void CallsConstructorOfMatchesAnyConstructorOfTheType()
    {
        Assert.True(
            new CodeInstruction(OpCodes.Call, TripleConstructor).CallsConstructorOf(typeof(Triple))
        );
        Assert.True(
            new CodeInstruction(OpCodes.Newobj, ListConstructor).CallsConstructorOf(
                typeof(List<int>)
            )
        );
    }

    [Fact]
    public static void CallsConstructorOfRejectsOtherTypesOpcodesAndOperands()
    {
        Assert.False(
            new CodeInstruction(OpCodes.Call, PairConstructor).CallsConstructorOf(typeof(Triple))
        );
        Assert.False(
            new CodeInstruction(OpCodes.Callvirt, TripleConstructor).CallsConstructorOf(
                typeof(Triple)
            )
        );
        Assert.False(
            new CodeInstruction(OpCodes.Call, ToStringMethod).CallsConstructorOf(typeof(object))
        );
    }

    [Fact]
    public static void LocalVariableIndexReadsShortFormLoadsAndStores()
    {
        Assert.Equal(0, new CodeInstruction(OpCodes.Ldloc_0).LocalVariableIndex());
        Assert.Equal(1, new CodeInstruction(OpCodes.Stloc_1).LocalVariableIndex());
        Assert.Equal(2, new CodeInstruction(OpCodes.Ldloc_2).LocalVariableIndex());
        Assert.Equal(3, new CodeInstruction(OpCodes.Stloc_3).LocalVariableIndex());
    }

    [Fact]
    public static void LocalVariableIndexReadsOperandOfLongFormLoadsAddressesAndStores()
    {
        Assert.Equal(4, new CodeInstruction(OpCodes.Ldloc_S, (byte)4).LocalVariableIndex());
        Assert.Equal(5, new CodeInstruction(OpCodes.Ldloca_S, 5).LocalVariableIndex());
        Assert.Equal(6, new CodeInstruction(OpCodes.Stloc_S, (byte)6).LocalVariableIndex());
        Assert.Equal(300, new CodeInstruction(OpCodes.Ldloc, (short)300).LocalVariableIndex());
        Assert.Equal(301, new CodeInstruction(OpCodes.Ldloca, 301).LocalVariableIndex());
        Assert.Equal(302, new CodeInstruction(OpCodes.Stloc, 302).LocalVariableIndex());
    }

    [Fact]
    public static void LocalVariableIndexReadsLocalBuilderOperand()
    {
        var method = new DynamicMethod("Locals", typeof(void), Type.EmptyTypes);
        var generator = method.GetILGenerator();
        _ = generator.DeclareLocal(typeof(int));
        var local = generator.DeclareLocal(typeof(string));

        Assert.Equal(1, new CodeInstruction(OpCodes.Stloc_S, local).LocalVariableIndex());
    }

    [Fact]
    public static void LocalVariableIndexRejectsInstructionsThatDoNotAccessALocal()
    {
        _ = Assert.ThrowsAny<ArgumentException>(() =>
            new CodeInstruction(OpCodes.Ldarg_0).LocalVariableIndex()
        );
        _ = Assert.ThrowsAny<ArgumentException>(() =>
            new CodeInstruction(OpCodes.Ldloc_S, "not a local").LocalVariableIndex()
        );
    }

    [Fact]
    public static void LoadsLocalMatchesValueLoadsOfThatLocal()
    {
        Assert.True(new CodeInstruction(OpCodes.Ldloc_2).LoadsLocal(2));
        Assert.True(new CodeInstruction(OpCodes.Ldloc_S, (byte)7).LoadsLocal(7));
        Assert.True(new CodeInstruction(OpCodes.Ldloc, 300).LoadsLocal(300));
    }

    [Fact]
    public static void LoadsLocalRejectsOtherLocalsAddressLoadsAndStores()
    {
        Assert.False(new CodeInstruction(OpCodes.Ldloc_2).LoadsLocal(3));
        Assert.False(new CodeInstruction(OpCodes.Ldloca_S, (byte)7).LoadsLocal(7));
        Assert.False(new CodeInstruction(OpCodes.Stloc_S, (byte)7).LoadsLocal(7));
        Assert.False(new CodeInstruction(OpCodes.Ldarg_0).LoadsLocal(0));
    }

    [Fact]
    public static void LoadSameLocalLoadsTheAccessedLocal()
    {
        var shortForm = new CodeInstruction(OpCodes.Stloc_3).LoadSameLocal();
        Assert.Equal(OpCodes.Ldloc_3, shortForm.opcode);
        Assert.Null(shortForm.operand);

        var byteForm = new CodeInstruction(OpCodes.Ldloca_S, (byte)4).LoadSameLocal();
        Assert.Equal(OpCodes.Ldloc_S, byteForm.opcode);
        Assert.Equal(4, byteForm.LocalVariableIndex());

        var longForm = new CodeInstruction(OpCodes.Stloc, 300).LoadSameLocal();
        Assert.Equal(OpCodes.Ldloc, longForm.opcode);
        Assert.Equal(300, longForm.LocalVariableIndex());
    }

    [Fact]
    public static void StoreSameLocalStoresIntoTheAccessedLocal()
    {
        var shortForm = new CodeInstruction(OpCodes.Ldloc_0).StoreSameLocal();
        Assert.Equal(OpCodes.Stloc_0, shortForm.opcode);
        Assert.Null(shortForm.operand);

        var byteForm = new CodeInstruction(OpCodes.Ldloc_S, (byte)8).StoreSameLocal();
        Assert.Equal(OpCodes.Stloc_S, byteForm.opcode);
        Assert.Equal(8, byteForm.LocalVariableIndex());

        var longForm = new CodeInstruction(OpCodes.Ldloc, 300).StoreSameLocal();
        Assert.Equal(OpCodes.Stloc, longForm.opcode);
        Assert.Equal(300, longForm.LocalVariableIndex());
    }
}
