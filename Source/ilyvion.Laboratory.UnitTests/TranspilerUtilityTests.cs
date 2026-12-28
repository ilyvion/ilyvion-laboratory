// TranspilerUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ilyvion.Laboratory.UnitTests;

public sealed class TranspilerUtilityTests
{
    private static void Target() { }

    private static readonly MethodInfo TargetMethod =
        typeof(TranspilerUtilityTests).GetMethod(
            nameof(Target),
            BindingFlags.NonPublic | BindingFlags.Static
        ) ?? throw new MissingMethodException(nameof(TranspilerUtilityTests), nameof(Target));

    [Fact]
    public static void InjectsDirectlyBeforeLastMatchWithExtrasBeforeCall()
    {
        var nop1 = new CodeInstruction(OpCodes.Nop);
        var ldc = new CodeInstruction(OpCodes.Ldc_I4_1);
        var extra = new CodeInstruction(OpCodes.Ldarg_0);
        var ret = new CodeInstruction(OpCodes.Ret);

        var result = TranspilerUtility
            .InjectCallBeforeReturn(
                [nop1, ldc, new CodeInstruction(OpCodes.Ldc_I4_1), ret],
                TargetMethod,
                i => i.opcode == OpCodes.Ldc_I4_1,
                [extra]
            )
            .ToList();

        Assert.Equal(6, result.Count);
        Assert.Equal(OpCodes.Ldc_I4_1, result[1].opcode);
        Assert.Equal(OpCodes.Ldarg_0, result[2].opcode);
        Assert.Equal(OpCodes.Call, result[3].opcode);
        Assert.Equal(TargetMethod, (MethodInfo)result[3].operand);
        Assert.Equal(OpCodes.Ldc_I4_1, result[4].opcode);
        Assert.Equal(OpCodes.Ret, result[5].opcode);
    }

    [Fact]
    public static void InjectsOnlyCallWithoutExtras()
    {
        var result = TranspilerUtility
            .InjectCallBeforeReturn(
                [new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Ret)],
                TargetMethod,
                i => i.opcode == OpCodes.Ldc_I4_1
            )
            .ToList();

        Assert.Equal(3, result.Count);
        Assert.Equal(OpCodes.Call, result[0].opcode);
        Assert.Equal(OpCodes.Ldc_I4_1, result[1].opcode);
        Assert.Equal(OpCodes.Ret, result[2].opcode);
    }

    [Fact]
    public static void NoMatchThrowsWithInstructions()
    {
        var instructions = new[]
        {
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Ret),
        };
        InjectCallBeforeReturnException? caught = null;
        try
        {
            _ = TranspilerUtility
                .InjectCallBeforeReturn(instructions, TargetMethod, i => i.opcode == OpCodes.Pop)
                .ToList();
        }
        catch (InjectCallBeforeReturnException e)
        {
            caught = e;
        }

        Assert.NotNull(caught);
        Assert.Equal(2, caught!.Instructions.Count());
        Assert.Contains(nameof(Target), caught.Message, StringComparison.Ordinal);
        Assert.Contains("no matching instruction", caught.Message, StringComparison.Ordinal);
    }

    [Fact]
    public static void InjectingIntoNoInstructionsThrows()
    {
        var exception = Assert.Throws<InjectCallBeforeReturnException>(() =>
            TranspilerUtility.InjectCallBeforeReturn([], TargetMethod, _ => true)
        );

        Assert.Empty(exception.Instructions);
        Assert.Contains("there are no instructions", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public static void InjectingWithNullArgumentsThrows()
    {
        CodeInstruction[] instructions =
        [
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Ret),
        ];

        Assert.Equal(
            "instructions",
            Assert
                .Throws<ArgumentNullException>(() =>
                    TranspilerUtility.InjectCallBeforeReturn(null!, TargetMethod, _ => true)
                )
                .ParamName
        );
        Assert.Equal(
            "methodToCall",
            Assert
                .Throws<ArgumentNullException>(() =>
                    TranspilerUtility.InjectCallBeforeReturn(instructions, null!, _ => true)
                )
                .ParamName
        );
    }

    [Fact]
    public static void PatchOrOriginalLogsAFailedInjection()
    {
        var logged = new List<string>();

        var result = TranspilerUtility
            .PatchOrOriginal(
                [new CodeInstruction(OpCodes.Nop), new CodeInstruction(OpCodes.Ret)],
                "patch Target",
                logged.Add,
                codeMatcher =>
                    _ = TranspilerUtility.InjectCallBeforeReturn(
                        codeMatcher.Instructions(),
                        TargetMethod,
                        i => i.opcode == OpCodes.Pop
                    )
            )
            .ToList();

        Assert.Equal(2, result.Count);
        Assert.Contains("no matching instruction", Assert.Single(logged), StringComparison.Ordinal);
    }

    [Fact]
    public static void InjectionExceptionWithoutADetailStillHasAMessage()
    {
        var exception = new InjectCallBeforeReturnException([]);

        Assert.Contains("inject", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public static void NotEndingInRetThrows()
    {
        InjectCallBeforeReturnException? caught = null;
        try
        {
            _ = TranspilerUtility
                .InjectCallBeforeReturn(
                    [new CodeInstruction(OpCodes.Nop), new CodeInstruction(OpCodes.Throw)],
                    TargetMethod,
                    i => i.opcode == OpCodes.Nop
                )
                .ToList();
        }
        catch (InjectCallBeforeReturnException e)
        {
            caught = e;
        }

        Assert.NotNull(caught);
        Assert.Contains(nameof(Target), caught!.Message, StringComparison.Ordinal);
        Assert.Contains(
            "the last instruction is throw, not ret",
            caught.Message,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public static void WidenShortBranchesMapsAllShortOpcodesAndKeepsOperands()
    {
        (OpCode Short, OpCode Long)[] pairs =
        [
            (OpCodes.Br_S, OpCodes.Br),
            (OpCodes.Brfalse_S, OpCodes.Brfalse),
            (OpCodes.Brtrue_S, OpCodes.Brtrue),
            (OpCodes.Beq_S, OpCodes.Beq),
            (OpCodes.Bne_Un_S, OpCodes.Bne_Un),
            (OpCodes.Bge_S, OpCodes.Bge),
            (OpCodes.Bgt_S, OpCodes.Bgt),
            (OpCodes.Ble_S, OpCodes.Ble),
            (OpCodes.Blt_S, OpCodes.Blt),
            (OpCodes.Bge_Un_S, OpCodes.Bge_Un),
            (OpCodes.Bgt_Un_S, OpCodes.Bgt_Un),
            (OpCodes.Ble_Un_S, OpCodes.Ble_Un),
            (OpCodes.Blt_Un_S, OpCodes.Blt_Un),
            (OpCodes.Leave_S, OpCodes.Leave),
        ];
        var label = new Label();
        var input = pairs.Select(p => new CodeInstruction(p.Short, label)).ToList();
        input.Add(new CodeInstruction(OpCodes.Nop));
        input.Add(new CodeInstruction(OpCodes.Br, label));

        var result = TranspilerUtility.WidenShortBranches(input).ToList();

        for (var i = 0; i < pairs.Length; i++)
        {
            Assert.Equal(pairs[i].Long, result[i].opcode);
            Assert.Equal(label, (Label)result[i].operand);
        }
        Assert.Equal(OpCodes.Nop, result[pairs.Length].opcode);
        Assert.Equal(OpCodes.Br, result[pairs.Length + 1].opcode);
    }

    [Fact]
    public static void PatchOrOriginalReturnsTranspiledInstructionsOnMatch()
    {
        var logged = new List<string>();

        var result = TranspilerUtility
            .PatchOrOriginal(
                [
                    new CodeInstruction(OpCodes.Nop),
                    new CodeInstruction(OpCodes.Ldc_I4_1),
                    new CodeInstruction(OpCodes.Ret),
                ],
                "patch Target",
                logged.Add,
                codeMatcher =>
                {
                    _ = codeMatcher.ExpectForward(i => i.opcode == OpCodes.Ldc_I4_1, "ldc.i4.1");
                    _ = codeMatcher.Insert([new CodeInstruction(OpCodes.Ldarg_0)]);
                }
            )
            .ToList();

        Assert.Empty(logged);
        Assert.Equal(4, result.Count);
        Assert.Equal(OpCodes.Ldarg_0, result[1].opcode);
        Assert.Equal(OpCodes.Ldc_I4_1, result[2].opcode);
    }

    [Fact]
    public static void PatchOrOriginalLogsAndReturnsUnmodifiedOriginalOnMismatch()
    {
        var logged = new List<string>();

        var result = TranspilerUtility
            .PatchOrOriginal(
                [new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Ret)],
                "reverse patch Target",
                logged.Add,
                codeMatcher =>
                {
                    _ = codeMatcher.ExpectForward(i => i.opcode == OpCodes.Ldc_I4_1, "ldc.i4.1");
                    codeMatcher.Opcode = OpCodes.Ldc_I4_2;
                    _ = codeMatcher.ExpectForward(i => i.opcode == OpCodes.Pop, "[pop]");
                }
            )
            .ToList();

        _ = Assert.Single(logged);
        Assert.Equal(
            "Could not reverse patch Target, IL does not match expectations: [pop] not found.",
            logged[0]
        );
        Assert.Equal(2, result.Count);
        Assert.Equal(OpCodes.Ldc_I4_1, result[0].opcode);
        Assert.Equal(OpCodes.Ret, result[1].opcode);
    }

    [Fact]
    public static void PatchOrOriginalLogsDirectlyThrownMismatch()
    {
        var logged = new List<string>();

        _ = TranspilerUtility
            .PatchOrOriginal(
                [new CodeInstruction(OpCodes.Ret)],
                "patch Target",
                logged.Add,
                _ => throw new TranspilerMismatchException("expected ldarg.0; was ret.")
            )
            .ToList();

        Assert.Equal(
            "Could not patch Target, IL does not match expectations: expected ldarg.0; was ret.",
            logged[0]
        );
    }

    [Fact]
    public static void ExpectBackwardsFindsEarlierInstruction()
    {
        var codeMatcher = new CodeMatcher([
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Ret),
        ]).End();

        _ = codeMatcher.ExpectBackwards(i => i.opcode == OpCodes.Ldarg_0, "ldarg.0");

        Assert.Equal(0, codeMatcher.Pos);
    }

    [Fact]
    public static void ExpectBackwardsThrowsWhenNotFound()
    {
        var codeMatcher = new CodeMatcher([new CodeInstruction(OpCodes.Ret)]).End();
        TranspilerMismatchException? caught = null;
        try
        {
            _ = codeMatcher.ExpectBackwards(i => i.opcode == OpCodes.Ldarg_0, "ldarg.0");
        }
        catch (TranspilerMismatchException e)
        {
            caught = e;
        }

        Assert.NotNull(caught);
        Assert.Equal("ldarg.0 not found.", caught!.Detail);
    }

    private static CodeMatcher MatcherWithTwoSequences() =>
        new([
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ret),
        ]);

    private static CodeMatch[] SequenceMatches() =>
        [new CodeMatch(OpCodes.Ldarg_0), new CodeMatch(OpCodes.Pop)];

    // In MatcherWithTwoSequences, both instructions occur, but never in this order.
    private static CodeMatch[] AbsentSequenceMatches() =>
        [new CodeMatch(OpCodes.Pop), new CodeMatch(OpCodes.Ldarg_0)];

    private static void ExpectMismatch(string detail, Action action)
    {
        TranspilerMismatchException? caught = null;
        try
        {
            action();
        }
        catch (TranspilerMismatchException e)
        {
            caught = e;
        }

        Assert.NotNull(caught);
        Assert.Equal(detail, caught.Detail);
    }

    [Fact]
    public static void ExpectMatchForwardMovesToStartOrEndOfNextSequence()
    {
        var start = MatcherWithTwoSequences();
        var end = MatcherWithTwoSequences();

        Assert.True(
            ReferenceEquals(start, start.ExpectMatchStartForward("sequence", SequenceMatches()))
        );
        Assert.True(ReferenceEquals(end, end.ExpectMatchEndForward("sequence", SequenceMatches())));

        Assert.Equal(1, start.Pos);
        Assert.Equal(2, end.Pos);
    }

    [Fact]
    public static void ExpectMatchBackwardsMovesToStartOrEndOfPreviousSequence()
    {
        var start = MatcherWithTwoSequences().End();
        var end = MatcherWithTwoSequences().End();

        Assert.True(
            ReferenceEquals(start, start.ExpectMatchStartBackwards("sequence", SequenceMatches()))
        );
        Assert.True(
            ReferenceEquals(end, end.ExpectMatchEndBackwards("sequence", SequenceMatches()))
        );

        Assert.Equal(4, start.Pos);
        Assert.Equal(5, end.Pos);
    }

    [Fact]
    public static void ExpectMatchThrowsWhenSequenceNotFound()
    {
        ExpectMismatch(
            "start forward not found.",
            () =>
                MatcherWithTwoSequences()
                    .ExpectMatchStartForward("start forward", AbsentSequenceMatches())
        );
        ExpectMismatch(
            "end forward not found.",
            () =>
                MatcherWithTwoSequences()
                    .ExpectMatchEndForward("end forward", AbsentSequenceMatches())
        );
        ExpectMismatch(
            "start backwards not found.",
            () =>
                MatcherWithTwoSequences()
                    .End()
                    .ExpectMatchStartBackwards("start backwards", AbsentSequenceMatches())
        );
        ExpectMismatch(
            "end backwards not found.",
            () =>
                MatcherWithTwoSequences()
                    .End()
                    .ExpectMatchEndBackwards("end backwards", AbsentSequenceMatches())
        );
    }

    [Fact]
    public static void ExpectReturnsMatcherWhenValidAndThrowsWhenOutOfBounds()
    {
        var codeMatcher = MatcherWithTwoSequences().Start();

        Assert.True(ReferenceEquals(codeMatcher, codeMatcher.Expect("first instruction")));
        Assert.Equal(0, codeMatcher.Pos);

        ExpectMismatch(
            "next instruction not found.",
            () => codeMatcher.End().Advance(1).Expect("next instruction")
        );
        ExpectMismatch(
            "previous instruction not found.",
            () => codeMatcher.Start().Advance(-1).Expect("previous instruction")
        );
    }

    [Fact]
    public static void PatchOrOriginalLogsAndReturnsOriginalOnSequenceMismatch()
    {
        var logged = new List<string>();

        var result = TranspilerUtility
            .PatchOrOriginal(
                [new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Ret)],
                "patch Target",
                logged.Add,
                codeMatcher =>
                {
                    _ = codeMatcher.ExpectMatchStartForward(
                        "ldc.i4.1; ret",
                        new CodeMatch(OpCodes.Ldc_I4_1),
                        new CodeMatch(OpCodes.Ret)
                    );
                    codeMatcher.Opcode = OpCodes.Ldc_I4_2;
                    _ = codeMatcher.ExpectMatchEndForward("[pop]", new CodeMatch(OpCodes.Pop));
                }
            )
            .ToList();

        _ = Assert.Single(logged);
        Assert.Equal(
            "Could not patch Target, IL does not match expectations: [pop] not found.",
            logged[0]
        );
        Assert.Equal(2, result.Count);
        Assert.Equal(OpCodes.Ldc_I4_1, result[0].opcode);
    }

    private sealed class IteratorOwner
    {
        internal IEnumerable<int> Iterate(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return GetHashCode() + i;
            }
        }

        internal int NotAnIterator() => GetHashCode();

        internal static IEnumerable<int> StaticIterate()
        {
            yield return 0;
        }
    }

    [Fact]
    public static void IteratorThisFieldFindsFieldHoldingThis()
    {
        var owner = new IteratorOwner();
        var iterator = owner.Iterate(1);

        var field = TranspilerUtility.IteratorThisField(
            AccessTools.Method(typeof(IteratorOwner), nameof(IteratorOwner.Iterate))!
        );

        Assert.NotNull(field);
        Assert.True(ReferenceEquals(owner, field!.GetValue(iterator)));
    }

    [Fact]
    public static void IteratorThisFieldReturnsNullForNonIterator()
    {
        var field = TranspilerUtility.IteratorThisField(
            AccessTools.Method(typeof(IteratorOwner), nameof(IteratorOwner.NotAnIterator))!
        );

        Assert.Null(field);
    }

    [Fact]
    public static void IteratorThisFieldThrowsForStaticMethod()
    {
        ArgumentException? caught = null;
        try
        {
            _ = TranspilerUtility.IteratorThisField(
                AccessTools.Method(typeof(IteratorOwner), nameof(IteratorOwner.StaticIterate))!
            );
        }
        catch (ArgumentException e)
        {
            caught = e;
        }

        Assert.NotNull(caught);
        Assert.Equal("iteratorMethod", caught!.ParamName);
    }
}
