// HealthReportScheduleTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class HealthReportScheduleTests
{
    private const float Delay = HealthReportSchedule.Delay;
    private const float MinInterval = HealthReportSchedule.MinInterval;
    private const float KnownProblemInterval = HealthReportSchedule.KnownProblemInterval;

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

    // An error in every tick must not cause constant saving, but after a crash, the report must not
    // have the count and the exception from the first time either.
    [Fact]
    public void AKnownProblemThatHappensAllTheTimeIsSavedOncePerLongInterval()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));

        List<int> saved = [];
        for (var second = 1; second <= 3 * (int)KnownProblemInterval; second++)
        {
            if (_schedule.IsDue(1, 1 + second, Delay + second))
            {
                saved.Add(second);
            }
        }

        var interval = (int)KnownProblemInterval;
        Assert.Equal([interval, 2 * interval, 3 * interval], saved);
    }

    [Fact]
    public void AKnownProblemThatHappensAgainOnceIsSavedOnce()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));

        Assert.False(_schedule.IsDue(1, 2, 10f));
        Assert.True(_schedule.IsDue(1, 2, Delay + KnownProblemInterval));
        Assert.False(_schedule.IsDue(1, 2, 10f * KnownProblemInterval));
        Assert.False(_schedule.IsDueWhenQuitting(1, 2));
    }

    [Fact]
    public void AKnownProblemIsNotSavedSoonAfterANewOne()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));
        Assert.False(_schedule.IsDue(2, 2, 200f));
        Assert.True(_schedule.IsDue(2, 2, 200f + Delay));

        Assert.False(_schedule.IsDue(2, 3, Delay + KnownProblemInterval));
        Assert.True(_schedule.IsDue(2, 3, 200f + Delay + KnownProblemInterval));
    }

    // A crash often follows soon after a new problem, so a report about a known one must not make it
    // wait longer.
    [Fact]
    public void SavingAKnownProblemDoesNotHoldUpANewOne()
    {
        Assert.False(_schedule.IsDue(1, 1, 0f));
        Assert.True(_schedule.IsDue(1, 1, Delay));
        var savedAgain = Delay + KnownProblemInterval;
        Assert.True(_schedule.IsDue(1, 2, savedAgain));

        Assert.False(_schedule.IsDue(2, 3, savedAgain + 1f));
        Assert.True(_schedule.IsDue(2, 3, savedAgain + 1f + Delay));
    }
}
