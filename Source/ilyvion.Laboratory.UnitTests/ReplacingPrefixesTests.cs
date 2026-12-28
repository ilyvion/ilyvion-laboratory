// ReplacingPrefixesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ilyvion.Laboratory.UnitTests;

public sealed class ReplacingPrefixesTests
{
    private static int _calls;

    private static bool Constant() => false;

    private static bool SeveralReturns(int value)
    {
        if (value > 1)
        {
            _calls++;
            return false;
        }
        _calls--;
        return false;
    }

    // Returns from inside a try go through a local variable, also in a release build.
    private static bool ReturnsFromTry(int value)
    {
        try
        {
            if (value > 1)
            {
                return false;
            }
            _calls++;
        }
        finally
        {
            _calls--;
        }
        return false;
    }

    private static bool True() => true;

    private static bool Sometimes(int value)
    {
        if (value > 1)
        {
            return true;
        }
        _calls++;
        return false;
    }

    private static bool SometimesFromTry(int value)
    {
        try
        {
            return value > 1 && Constant();
        }
        finally
        {
            _calls++;
        }
    }

    private static bool Choice(bool choose, bool value) => choose && value;

    private static bool Calls() => Constant();

    private static bool Argument(bool value) => value;

    private static bool Throws() => throw new InvalidOperationException();

    private static int Zero() => 0;

    private static void Nothing() { }

    private static bool AlwaysSkips(string name) =>
        ReplacingPrefixes.AlwaysSkipsOriginal(
            AccessTools.Method(typeof(ReplacingPrefixesTests), name)!
        );

    [Theory]
    [InlineData(nameof(Constant))]
    [InlineData(nameof(SeveralReturns))]
    [InlineData(nameof(ReturnsFromTry))]
    public void AMethodWhoseEveryReturnIsFalseAlwaysSkips(string name) =>
        Assert.True(AlwaysSkips(name));

    [Theory]
    [InlineData(nameof(True))]
    [InlineData(nameof(Sometimes))]
    [InlineData(nameof(SometimesFromTry))]
    [InlineData(nameof(Choice))]
    [InlineData(nameof(Calls))]
    [InlineData(nameof(Argument))]
    [InlineData(nameof(Throws))]
    [InlineData(nameof(Zero))]
    [InlineData(nameof(Nothing))]
    public void AnyOtherMethodDoesNot(string name) => Assert.False(AlwaysSkips(name));

    [Fact]
    public void AMethodWhoseCodeCannotBeReadDoesNot()
    {
        // An abstract method has no code.
        var method = AccessTools.Method(typeof(IDictionary), nameof(IDictionary.Contains))!;

        Assert.False(ReplacingPrefixes.AlwaysSkipsOriginal(method));
    }

    private static CodeInstruction Labelled(OpCode opcode) => new(opcode) { labels = [default] };

    // What the compiler makes of 'return false' in a debug build.
    [Fact]
    public void ALocalThatIsOnlySetToFalseIsFalse() =>
        Assert.True(
            ReplacingPrefixes.AlwaysReturnsFalse([
                new(OpCodes.Nop),
                new(OpCodes.Ldc_I4_0),
                new(OpCodes.Stloc_0),
                Labelled(OpCodes.Ldloc_0),
                new(OpCodes.Ret),
            ])
        );

    [Fact]
    public void ALocalThatIsAlsoSetToTrueIsNot() =>
        Assert.False(
            ReplacingPrefixes.AlwaysReturnsFalse([
                new(OpCodes.Ldc_I4_0),
                new(OpCodes.Stloc_0),
                new(OpCodes.Ldc_I4_1),
                new(OpCodes.Stloc_0),
                new(OpCodes.Ldloc_0),
                new(OpCodes.Ret),
            ])
        );

    [Fact]
    public void ALocalWhoseAddressIsUsedIsNot() =>
        Assert.False(
            ReplacingPrefixes.AlwaysReturnsFalse([
                new(OpCodes.Ldc_I4_0),
                new(OpCodes.Stloc_0),
                new(OpCodes.Ldloca_S, (byte)0),
                new(OpCodes.Call, null),
                new(OpCodes.Ldloc_0),
                new(OpCodes.Ret),
            ])
        );

    // Another part of the method can jump to the instruction with a value of its own.
    [Fact]
    public void AReturnOrStoreThatIsJumpedToIsNot()
    {
        Assert.False(
            ReplacingPrefixes.AlwaysReturnsFalse([new(OpCodes.Ldc_I4_0), Labelled(OpCodes.Ret)])
        );
        Assert.False(
            ReplacingPrefixes.AlwaysReturnsFalse([
                new(OpCodes.Ldc_I4_0),
                Labelled(OpCodes.Stloc_0),
                new(OpCodes.Ldloc_0),
                new(OpCodes.Ret),
            ])
        );
    }
}
