// EitherTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class EitherTests
{
    // Regression guard for commit 0bf0f96: LeftAnd/RightAnd's XML docs previously described the
    // opposite of what the implementation did (docs said "returns other if Left", the code
    // actually re-wraps this instance's own value if Left, and only falls back to `other` when
    // this instance is the opposite side). The implementation itself didn't change, but these
    // tests pin the actually-correct behavior described by the corrected docs.

    [Fact]
    public static void LeftAndReturnsLeftValueRewrappedWhenLeft()
    {
        Either<int, string> either = 1;
        var result = either.LeftAnd(Either<int, bool>.Right(true));

        Assert.True(result.IsLeft);
        Assert.Equal(1, result.UnwrapLeft());
    }

    [Fact]
    public static void LeftAndReturnsOtherWhenRight()
    {
        Either<int, string> either = "right";
        var other = Either<int, bool>.Right(true);
        var result = either.LeftAnd(other);

        Assert.True(ReferenceEquals(result, other));
    }

    [Fact]
    public static void LeftAndThrowsOnNullOther()
    {
        Either<int, string> either = 1;

        _ = Assert.ThrowsAny<Exception>(() => either.LeftAnd<bool>(null!));
    }

    [Fact]
    public static void RightAndReturnsRightValueRewrappedWhenRight()
    {
        Either<int, string> either = "right";
        var result = either.RightAnd(Either<bool, string>.Left(true));

        Assert.True(result.IsRight);
        Assert.Equal("right", result.UnwrapRight());
    }

    [Fact]
    public static void RightAndReturnsOtherWhenLeft()
    {
        Either<int, string> either = 1;
        var other = Either<bool, string>.Left(true);
        var result = either.RightAnd(other);

        Assert.True(ReferenceEquals(result, other));
    }

    [Fact]
    public static void RightAndThrowsOnNullOther()
    {
        Either<int, string> either = "right";

        _ = Assert.ThrowsAny<Exception>(() => either.RightAnd<bool>(null!));
    }
}
