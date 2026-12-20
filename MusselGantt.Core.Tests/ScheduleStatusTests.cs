namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ScheduleStatusTests
{
    [Fact]
    public void TasksBehindTheExpectedProgressAreLate()
    {
        var gantt = Create(Task("t", Nov(2), Nov(13)) with { Progress = 20 });

        var status = gantt.Snapshot.GetScheduleStatus("t", F(Nov(6)));

        Assert.Equal(50, status.ExpectedProgress);
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 50, 3, GanttLateReason.Progress), status);
    }

    [Fact]
    public void WholePercentsBelowTheExactExpectationAreNotLate()
    {
        var onTime = Create(Task("t", Nov(2), Nov(4)) with { Progress = 33 });
        var behind = Create(Task("t", Nov(2), Nov(4)) with { Progress = 32 });

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.OnSchedule, 33, 0), onTime.Snapshot.GetScheduleStatus("t", F(Nov(2))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 33, 0.04, GanttLateReason.Progress), behind.Snapshot.GetScheduleStatus("t", F(Nov(2))));
    }

    [Fact]
    public void TasksNotStartedAfterTheirStartAreLateToStart()
    {
        var gantt = Create(Task("t", Nov(2), Nov(6)));

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 40, 2, GanttLateReason.Start), gantt.Snapshot.GetScheduleStatus("t", F(Nov(3))));
        Assert.Equal(GanttScheduleState.OnSchedule, gantt.Snapshot.GetScheduleStatus("t", F(Nov(1))).State);
    }

    [Fact]
    public void UnfinishedTasksPastTheirFinishGetLaterEveryWorkingDay()
    {
        var gantt = Create(Task("t", Nov(2), Nov(3)) with { Progress = 50 });

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 100, 1, GanttLateReason.Finish), gantt.Snapshot.GetScheduleStatus("t", F(Nov(3))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 100, 4, GanttLateReason.Finish), gantt.Snapshot.GetScheduleStatus("t", F(Nov(6))));
        Assert.Equal(4, gantt.Snapshot.GetScheduleStatus("t", F(Nov(8))).Days);
    }

    [Fact]
    public void TasksBeyondTheExpectedProgressAreAhead()
    {
        var running = Create(Task("t", Nov(2), Nov(13)) with { Progress = 80 });
        var early = Create(Task("t", Nov(9), Nov(13)) with { Progress = 40 });
        var finished = Create(Task("t", Nov(2), Nov(13)) with { Progress = 100 });

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Ahead, 50, 3), running.Snapshot.GetScheduleStatus("t", F(Nov(6))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Ahead, 0, 4), early.Snapshot.GetScheduleStatus("t", F(Nov(4))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Ahead, 50, 5), finished.Snapshot.GetScheduleStatus("t", F(Nov(6))));
    }

    [Fact]
    public void FinishedPastTasksAndUnstartedFutureTasksAreOnSchedule()
    {
        var gantt = Create(Task("done", Nov(2), Nov(3)) with { Progress = 100 }, Task("later", Nov(9), Nov(13)));

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.OnSchedule, 100, 0), gantt.Snapshot.GetScheduleStatus("done", F(Nov(6))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.OnSchedule, 0, 0), gantt.Snapshot.GetScheduleStatus("later", F(Nov(6))));
    }

    [Fact]
    public void NonWorkingDaysAddNoExpectedWork()
    {
        var gantt = Create(Task("t", Nov(2), Nov(13)) with { Progress = 50 });

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.OnSchedule, 50, 0), gantt.Snapshot.GetScheduleStatus("t", F(Nov(8))));
    }

    [Fact]
    public void MilestonesAreDueAtTheEndOfTheirDay()
    {
        var open = Create(Milestone("m", Nov(4)));
        var reached = Create(Milestone("m", Nov(4)) with { Progress = 100 });

        Assert.Equal(GanttScheduleState.OnSchedule, open.Snapshot.GetScheduleStatus("m", F(Nov(3))).State);
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 100, 0, GanttLateReason.Finish), open.Snapshot.GetScheduleStatus("m", F(Nov(4))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 100, 2, GanttLateReason.Finish), open.Snapshot.GetScheduleStatus("m", F(Nov(6))));
        Assert.Equal(GanttScheduleState.OnSchedule, reached.Snapshot.GetScheduleStatus("m", F(Nov(6))).State);
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Ahead, 0, 2), reached.Snapshot.GetScheduleStatus("m", F(Nov(2))));
    }

    [Fact]
    public void GroupsAndTheProjectAreJudgedFromWhatTheyAddUp()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(6), "g") with { Progress = 100 },
            Task("b", Nov(9), Nov(13), "g"),
            Task("c", Nov(16), Nov(20)));

        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 70, 2, GanttLateReason.Progress), gantt.Snapshot.GetScheduleStatus("g", F(Nov(10))));
        Assert.Equal(new GanttScheduleStatus(GanttScheduleState.Late, 46, 2.05, GanttLateReason.Progress), gantt.Snapshot.GetScheduleStatus(F(Nov(10))));
        Assert.Equal(["g", "b"], gantt.Snapshot.GetLateTasks(F(Nov(10))).Select(static x => x.Id));
        Assert.Empty(gantt.Snapshot.GetLateTasks(F(Nov(6))));
    }

    [Fact]
    public void UnknownTasksAndEmptySchedulesAreOnSchedule()
    {
        var gantt = new Gantt();

        Assert.Equal(GanttScheduleState.OnSchedule, gantt.Snapshot.GetScheduleStatus("x", F(Nov(2))).State);
        Assert.Equal(GanttScheduleState.OnSchedule, gantt.Snapshot.GetScheduleStatus(F(Nov(2))).State);
        Assert.Empty(gantt.Snapshot.GetLateTasks(F(Nov(2))));
    }

    [Theory]
    [InlineData("en-US", 4.2, "Behind schedule (4.2d)")]
    [InlineData("ja-JP", 4.2, "進捗遅延(4.2日)")]
    [InlineData("en-US", 6.08, "Behind schedule (6.1d)")]
    [InlineData("en-US", 0.04, "Behind schedule (0.1d)")]
    [InlineData("en-US", 5, "Behind schedule (5d)")]
    [InlineData("en-US", 0, "Behind schedule")]
    public void LateTextsGiveTheReasonAndTheDaysRoundedUp(string culture, double days, string expected)
    {
        var info = CultureInfo.GetCultureInfo(culture);
        var options = MusselGanttOptions.Default;

        var text = options.LateText(new GanttScheduleStatus(GanttScheduleState.Late, 50, days, GanttLateReason.Progress), options.LanguageFor(info), info);

        Assert.Equal(expected, text);
    }
}
