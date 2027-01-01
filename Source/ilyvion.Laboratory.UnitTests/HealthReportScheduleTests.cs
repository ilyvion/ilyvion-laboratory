// HealthReportScheduleTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class HealthReportScheduleTests
{
    private const float Delay = HealthReportSchedule.Delay;
    private const float MinInterval = HealthReportSchedule.MinInterval;

    private readonly HealthReportSchedule _schedule = new();

    [Fact]
    public void NothingIsSavedWithoutAProblem()
    {
        Assert.False(_schedule.IsDue(0, 0, 0f));
        Assert.False(_schedule.IsDue(0, 0, 1000f));
    }

    [Fact]
    public void AProblemIsSavedOnceAfterTheDelay()
    {
        Assert.False(_schedule.IsDue(1, 0, 100f));
        Assert.False(_schedule.IsDue(1, 0, 100f + (Delay / 2f)));
        Assert.True(_schedule.IsDue(1, 0, 100f + Delay));
        Assert.False(_schedule.IsDue(1, 0, 100f + Delay));
        Assert.False(_schedule.IsDue(1, 0, 1000f));
    }

    // Waiting again for each problem would never save anything while there are always new ones.
    [Fact]
    public void MoreProblemsDuringTheDelayDoNotExtendIt()
    {
        Assert.False(_schedule.IsDue(1, 0, 100f));
        Assert.False(_schedule.IsDue(5, 0, 100f + (Delay / 2f)));
        Assert.True(_schedule.IsDue(9, 0, 100f + Delay));
        Assert.False(_schedule.IsDue(9, 0, 1000f));
    }

    [Fact]
    public void NewProblemsAllTheTimeAreOnlySavedOncePerInterval()
    {
        var saved = 0;
        for (var second = 0; second < 10 * (int)MinInterval; second++)
        {
            if (_schedule.IsDue(second + 1, 0, second))
            {
                saved++;
            }
        }

        Assert.Equal(10, saved);
    }

    [Fact]
    public void AProblemSoonAfterASaveIsSavedAtTheEndOfTheInterval()
    {
        Assert.False(_schedule.IsDue(1, 0, 0f));
        Assert.True(_schedule.IsDue(1, 0, Delay));

        Assert.False(_schedule.IsDue(2, 0, Delay + 1f));
        Assert.False(_schedule.IsDue(2, 0, Delay + MinInterval - 1f));
        Assert.True(_schedule.IsDue(2, 0, Delay + MinInterval));
    }

    [Fact]
    public void QuittingSavesAProblemWithoutWaitingForTheDelay()
    {
        Assert.False(_schedule.IsDue(1, 0, 100f));

        Assert.True(_schedule.IsDueWhenQuitting(1, 0));
        Assert.False(_schedule.IsDueWhenQuitting(1, 0));
        Assert.False(_schedule.IsDue(1, 0, 1000f));
    }

    [Fact]
    public void QuittingSavesAProblemWithoutWaitingForTheInterval()
    {
        Assert.False(_schedule.IsDue(1, 0, 0f));
        Assert.True(_schedule.IsDue(1, 0, Delay));

        Assert.True(_schedule.IsDueWhenQuitting(2, 0));
    }

    [Fact]
    public void QuittingSavesNothingIfAllProblemsAreSaved()
    {
        Assert.False(_schedule.IsDueWhenQuitting(0, 0));

        Assert.False(_schedule.IsDue(1, 0, 0f));
        Assert.True(_schedule.IsDue(1, 0, Delay));
        Assert.False(_schedule.IsDueWhenQuitting(1, 0));
    }

    // Regression guard: the report then had an old count and an old exception.
    [Fact]
    public void QuittingSavesAKnownProblemThatHappenedAgainOnce()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));

        Assert.True(_schedule.IsDueWhenQuitting(1, 1000));
        Assert.False(_schedule.IsDueWhenQuitting(1, 1000));
    }

    [Fact]
    public void QuittingSavesNothingIfTheReportHasTheLatestFailure()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 5, Delay));

        Assert.False(_schedule.IsDueWhenQuitting(1, 5));
    }

    // An error in every tick would otherwise cause a report every minute.
    [Fact]
    public void AKnownProblemThatHappensAgainIsNotSavedWhileTheGameRuns()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));

        for (var second = 1; second < 10 * (int)MinInterval; second++)
        {
            Assert.False(_schedule.IsDue(1, 1 + second, Delay + second));
        }
    }
}
