// HealthReportScheduleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class HealthReportScheduleTests
{
    private const float Delay = HealthReportSchedule.Delay;
    private const float MinInterval = HealthReportSchedule.MinInterval;

    private readonly HealthReportSchedule _schedule = new();

    [Fact]
    public void NothingIsSavedWithoutAProblem()
    {
        Assert.False(_schedule.IsDue(0, 0f));
        Assert.False(_schedule.IsDue(0, 1000f));
    }

    [Fact]
    public void AProblemIsSavedOnceAfterTheDelay()
    {
        Assert.False(_schedule.IsDue(1, 100f));
        Assert.False(_schedule.IsDue(1, 100f + (Delay / 2f)));
        Assert.True(_schedule.IsDue(1, 100f + Delay));
        Assert.False(_schedule.IsDue(1, 100f + Delay));
        Assert.False(_schedule.IsDue(1, 1000f));
    }

    // Waiting again for each problem would never save anything while there are always new ones.
    [Fact]
    public void MoreProblemsDuringTheDelayDoNotExtendIt()
    {
        Assert.False(_schedule.IsDue(1, 100f));
        Assert.False(_schedule.IsDue(5, 100f + (Delay / 2f)));
        Assert.True(_schedule.IsDue(9, 100f + Delay));
        Assert.False(_schedule.IsDue(9, 1000f));
    }

    [Fact]
    public void NewProblemsAllTheTimeAreOnlySavedOncePerInterval()
    {
        var saved = 0;
        for (var second = 0; second < 10 * (int)MinInterval; second++)
        {
            if (_schedule.IsDue(second + 1, second))
            {
                saved++;
            }
        }

        Assert.Equal(10, saved);
    }

    [Fact]
    public void AProblemSoonAfterASaveIsSavedAtTheEndOfTheInterval()
    {
        Assert.False(_schedule.IsDue(1, 0f));
        Assert.True(_schedule.IsDue(1, Delay));

        Assert.False(_schedule.IsDue(2, Delay + 1f));
        Assert.False(_schedule.IsDue(2, Delay + MinInterval - 1f));
        Assert.True(_schedule.IsDue(2, Delay + MinInterval));
    }

    [Fact]
    public void QuittingSavesAProblemWithoutWaitingForTheDelay()
    {
        Assert.False(_schedule.IsDue(1, 100f));

        Assert.True(_schedule.IsDueWhenQuitting(1));
        Assert.False(_schedule.IsDueWhenQuitting(1));
        Assert.False(_schedule.IsDue(1, 1000f));
    }

    [Fact]
    public void QuittingSavesAProblemWithoutWaitingForTheInterval()
    {
        Assert.False(_schedule.IsDue(1, 0f));
        Assert.True(_schedule.IsDue(1, Delay));

        Assert.True(_schedule.IsDueWhenQuitting(2));
    }

    [Fact]
    public void QuittingSavesNothingIfAllProblemsAreSaved()
    {
        Assert.False(_schedule.IsDueWhenQuitting(0));

        Assert.False(_schedule.IsDue(1, 0f));
        Assert.True(_schedule.IsDue(1, Delay));
        Assert.False(_schedule.IsDueWhenQuitting(1));
    }
}
