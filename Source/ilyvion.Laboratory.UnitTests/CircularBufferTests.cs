// CircularBufferTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.UnitTests;

public sealed class CircularBufferTests
{
    [Fact]
    public static void NegativeIndexerGetThrows()
    {
        // Regression guard: a negative index used to wrap around via InternalIndex's modulo
        // arithmetic instead of being rejected, silently returning the wrong element.
        var buffer = new CircularBuffer<int>(3);
        buffer.PushBack(1);
        buffer.PushBack(2);
        buffer.PushBack(3);
        // Advance _start past 0 so a negative index would otherwise wrap into bounds.
        buffer.PushBack(4);

        _ = Assert.ThrowsAny<Exception>(() => _ = buffer[-1]);
    }

    [Fact]
    public static void NegativeIndexerSetThrows()
    {
        var buffer = new CircularBuffer<int>(3);
        buffer.PushBack(1);
        buffer.PushBack(2);
        buffer.PushBack(3);
        buffer.PushBack(4);

        _ = Assert.ThrowsAny<Exception>(() => buffer[-1] = 0);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public static void IndexesOutsideTheElementsThrowAnArgumentException(int index)
    {
        var buffer = new CircularBuffer<int>(3, [1, 2]);

        _ = Assert.Throws<ArgumentException>(() => _ = buffer[index]);
        _ = Assert.Throws<ArgumentException>(() => buffer[index] = 0);
    }

    [Fact]
    public static void IndexingAnEmptyBufferThrowsAnArgumentException()
    {
        var buffer = new CircularBuffer<int>(3);

        _ = Assert.Throws<ArgumentException>(() => _ = buffer[0]);
        _ = Assert.Throws<ArgumentException>(() => buffer[0] = 0);
    }

    [Fact]
    public static void AWrappedBufferCanBeReadAsAReadOnlyList()
    {
        var buffer = new CircularBuffer<int>(3, [1, 2, 3]);
        buffer.PushBack(4);

        var list = Assert.IsAssignableFrom<IReadOnlyList<int>>(buffer);

        Assert.Equal(3, list.Count);
        Assert.Equal(2, list[0]);
        Assert.Equal(3, list[1]);
        Assert.Equal(4, list[2]);
    }

    [Fact]
    public static void CountIsTheNumberOfElementsAndNotTheCapacity()
    {
        var buffer = new CircularBuffer<int>(3);
        List<int> counts = [buffer.Count];

        buffer.PushBack(1);
        buffer.PushFront(0);
        counts.Add(buffer.Count);

        buffer.PopBack();
        counts.Add(buffer.Count);

        buffer.Clear();
        counts.Add(buffer.Count);

        Assert.Equal([0, 2, 1, 0], counts);
    }

    [Fact]
    public static void PushFrontAddsBeforeTheOtherElements()
    {
        var buffer = new CircularBuffer<int>(4, [1, 2]);

        buffer.PushFront(0);

        Assert.Equal(3, buffer.Size);
        Assert.Equal(0, buffer.Front());
        Assert.Equal(2, buffer.Back());
        var array = buffer.ToArray();
        Assert.Equal([0, 1, 2], array);
    }

    [Fact]
    public static void PushFrontOnAFullBufferDropsTheBack()
    {
        var buffer = new CircularBuffer<int>(3, [1, 2, 3]);

        buffer.PushFront(0);

        Assert.True(buffer.IsFull);
        Assert.Equal(0, buffer.Front());
        Assert.Equal(2, buffer.Back());
        var array = buffer.ToArray();
        Assert.Equal([0, 1, 2], array);
    }

    [Fact]
    public static void PushFrontAndPushBackCanBeMixed()
    {
        var buffer = new CircularBuffer<int>(3);

        buffer.PushFront(2);
        buffer.PushBack(3);
        buffer.PushFront(1);
        buffer.PushBack(4);

        var array = buffer.ToArray();
        Assert.Equal([2, 3, 4], array);
        Assert.Equal([2, 3, 4], buffer.AsEnumerable());
        Assert.Equal(3, buffer[1]);
    }

    [Fact]
    public static void ToArraySegmentsOfAnEmptyBufferHasTwoEmptySegments()
    {
        var segments = new CircularBuffer<int>(3).ToArraySegments();

        Assert.Equal(2, segments.Count);
        Assert.All(segments, segment => Assert.Equal(0, segment.Count));
    }

    [Fact]
    public static void ToArraySegmentsOfAContiguousBufferHasOneFilledSegment()
    {
        var segments = new CircularBuffer<int>(3, [1, 2]).ToArraySegments();

        Assert.Equal(2, segments.Count);
        Assert.Equal([1, 2], segments[0].AsEnumerable());
        Assert.Equal(0, segments[1].Count);
    }

    [Fact]
    public static void ToArraySegmentsOfAWrappedBufferSplitsItInOrder()
    {
        var buffer = new CircularBuffer<int>(3, [1, 2, 3]);
        buffer.PushBack(4);

        var segments = buffer.ToArraySegments();

        Assert.Equal(2, segments.Count);
        Assert.Equal([2, 3], segments[0].AsEnumerable());
        Assert.Equal([4], segments[1].AsEnumerable());
    }
}
