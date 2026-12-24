// GraphRendererTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.UnitTests;

public sealed class GraphRendererTests
{
    // Regression guard for commit 20d259d: the length check used to be gated behind
    // DrawTargetLine, so a mismatched targetData length went unvalidated whenever
    // DrawTargetLine was false, only to blow up later when the data was consumed.
    [Fact]
    public static void ValidateTargetDataLengthThrowsOnMismatchRegardlessOfDrawTargetLine()
    {
        int[][] data =
        [
            [1, 2],
            [3, 4],
        ];
        int[]?[] targetData =
        [
            [1, 2],
        ];

        _ = Assert.ThrowsAny<Exception>(() =>
            GraphRenderer.ValidateTargetDataLength(data, targetData)
        );
    }
}
