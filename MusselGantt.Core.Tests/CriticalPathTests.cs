namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class CriticalPathTests
{
    [Fact]
    public void TheChainThatSetsTheFinishIsCriticalAndOtherTasksHaveSlack()
    {
        var path = Chain().Snapshot.GetCriticalPath(0, false);

        Assert.Equal(["a", "b", "c"], Ids(path.Tasks));
        Assert.Equal(["a>b", "b>c"], Keys(path.Dependencies));
        Assert.Equal([0, 0, 0, 3, 4], Slack(path, "a", "b", "c", "d", "e"));
        Assert.Equal(F(Nov(6)), path.GetLateFinish("d"));
        Assert.Equal(F(Nov(11)), path.GetLateFinish("e"));
        Assert.Equal(F(Nov(11)), path.GetLateFinish("c"));
    }

    [Fact]
    public void TheSlackLimitAddsTasksButNotDependenciesWithSlack()
    {
        var path = Chain().Snapshot.GetCriticalPath(3, false);

        Assert.Equal(["a", "b", "c", "d"], Ids(path.Tasks));
        Assert.Equal(["a>b", "b>c"], Keys(path.Dependencies));
    }

    [Fact]
    public void MultipleCriticalPathsEndAtEveryTaskWithoutSuccessors()
    {
        var gantt = Chain();
        gantt.Add(Task("x", Nov(2), Nov(3)));
        gantt.Add(Task("y", Nov(4), Nov(5)));
        gantt.Connect(Link("x", "y"));

        var single = gantt.Snapshot.GetCriticalPath(0, false);
        var multiple = gantt.Snapshot.GetCriticalPath(0, true);

        Assert.Equal(4, single.GetSlack("y"));
        Assert.Equal(4, single.GetSlack("x"));
        Assert.Equal(["a", "b", "c", "e", "x", "y"], Ids(multiple.Tasks));
        Assert.Equal(3, multiple.GetSlack("d"));
        Assert.Contains(multiple.Dependencies, static x => x.Key == new GanttDependencyKey("x", "y"));
    }

    [Fact]
    public void CompletedTasksHaveNoSlackAndGroupsTakeTheSmallestSlack()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(4), "g") with { Progress = 100 },
            Task("b", Nov(5), Nov(6), "g"),
            Task("c", Nov(9), Nov(11)),
            Task("d", Nov(2), Nov(3), "g"));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal(["g", "b", "c"], Ids(path.Tasks));
        Assert.Equal(["b>c"], Keys(path.Dependencies));
        Assert.Null(path.GetSlack("a"));
        Assert.Null(path.GetLateFinish("a"));
        Assert.Equal(0, path.GetSlack("g"));
        Assert.Null(path.GetLateFinish("g"));
        Assert.Equal(6, path.GetSlack("d"));
    }

    [Fact]
    public void GroupLinksCountForTheTasksInside()
    {
        var gantt = Create(
            Task("needs", Nov(2), Nov(4)),
            Task("other", Nov(4), Nov(6)),
            Task("g", Nov(9), Nov(9)),
            Task("build", Nov(9), Nov(11), "g"),
            Task("test", Nov(12), Nov(13), "g"),
            Milestone("launch", Nov(13)));
        gantt.Connect(Link("needs", "build"));
        gantt.Connect(Link("other", "g"));
        gantt.Connect(Link("build", "test"));
        gantt.Connect(Link("test", "launch"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal(["other", "g", "build", "test", "launch"], Ids(path.Tasks));
        Assert.Equal(["other>g", "build>test", "test>launch"], Keys(path.Dependencies));
        Assert.Equal(2, path.GetSlack("needs"));
        Assert.Equal(F(Nov(6)), path.GetLateFinish("needs"));
    }

    [Fact]
    public void LinksFromTheStartOfAGroupOnlyLimitTheTasksThatStartWithIt()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(3), "g"),
            Task("b", Nov(4), Nov(5), "g"),
            Task("c", Nov(3), Nov(10)));
        gantt.Connect(Link("g", "c", GanttDependencyType.StartToStart));

        Assert.Equal([1, 3], Slack(gantt.Snapshot.GetCriticalPath(0, false), "a", "b"));
    }

    [Fact]
    public void GroupsCountTheSlackInTheDaysOfTheProjectCalendar()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "every", WeekDays = [] }], GanttCalendar.Default.Id);
        gantt.Add(Task("g", Nov(2), Nov(2)));
        gantt.Add(Task("a", Nov(5), Nov(6), "g") with { CalendarId = "every" });
        gantt.Add(Task("z", Nov(2), Nov(10)));

        Assert.Equal([2, 4], Slack(gantt.Snapshot.GetCriticalPath(0, false), "g", "a"));
    }

    [Fact]
    public void AViolatedDependencyGivesNegativeSlack()
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(6)),
            Task("b", Nov(4), Nov(5)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("a", "b"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal(-2, path.GetSlack("a"));
        Assert.Equal(F(Nov(4)), path.GetLateFinish("a"));
        Assert.Equal(1, path.GetSlack("b"));
        Assert.Equal(["a"], Ids(path.Tasks));
        Assert.Empty(path.Dependencies);
    }

    [Fact]
    public void FinishToFinishAndCalendarLagsAreCountedBackward()
    {
        var finish = Create(Task("a", Nov(2), Nov(4)), Task("b", Nov(3), Nov(6)));
        finish.Connect(Link("a", "b", GanttDependencyType.FinishToFinish));
        var calendar = Create(Task("a", Nov(2), Nov(6)), Task("b", Nov(9), Nov(10)));
        calendar.Connect(Link("a", "b", lag: 1, unit: GanttLagUnit.CalendarDays));

        Assert.Equal(2, finish.Snapshot.GetCriticalPath(0, false).GetSlack("a"));
        var path = calendar.Snapshot.GetCriticalPath(0, false);
        Assert.Equal(0, path.GetSlack("a"));
        Assert.Equal(["a>b"], Keys(path.Dependencies));
    }

    [Fact]
    public void AnEmptyScheduleAndUnknownTasksHaveNoCriticalPath()
    {
        var empty = new Gantt().Snapshot.GetCriticalPath(0, false);
        var path = Chain().Snapshot.GetCriticalPath(0, false);

        Assert.Empty(empty.Tasks);
        Assert.Empty(empty.Dependencies);
        Assert.Null(empty.GetSlack("a"));
        Assert.Null(path.GetSlack("missing"));
        Assert.Null(path.GetLateFinish("missing"));
    }

    [Fact]
    public void DeadlinesLimitTheLateFinishWithoutMovingTasks()
    {
        var gantt = Chain();
        gantt.Replace(gantt.Find("b")! with { Deadline = F(Nov(6)) });
        gantt.Replace(gantt.Find("e")! with { Deadline = F(Nov(4)) });

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal([0, 0, 0, 3, -1], Slack(path, "a", "b", "c", "d", "e"));
        Assert.Equal(F(Nov(4)), path.GetLateFinish("e"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "e"));
        Assert.Equal(["a", "b", "c", "e"], Ids(path.Tasks));
    }

    [Fact]
    public void DeadlinesOfGroupsLimitEveryDescendant()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)) with { Deadline = F(Nov(9)) },
            Task("a", Nov(2), Nov(3), "g"),
            Task("b", Nov(4), Nov(5), "g"),
            Task("z", Nov(2), Nov(13)));
        gantt.Connect(Link("a", "b"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal([2, 2, 2], Slack(path, "a", "b", "g"));
        Assert.Equal(F(Nov(9)), path.GetLateFinish("b"));
        Assert.Equal(F(Nov(5)), path.GetLateFinish("a"));
    }

    [Theory]
    [InlineData(GanttConstraintType.FinishNoLaterThan, 9, 2)]
    [InlineData(GanttConstraintType.StartNoLaterThan, 5, 1)]
    [InlineData(GanttConstraintType.MustFinishOn, 5, 0)]
    [InlineData(GanttConstraintType.MustStartOn, 4, 0)]
    [InlineData(GanttConstraintType.StartNoEarlierThan, 2, 6)]
    [InlineData(GanttConstraintType.FinishNoEarlierThan, 2, 6)]
    public void UpperAndFixedConstraintsLimitTheLateFinish(GanttConstraintType type, int day, int expected)
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(3)),
            Task("b", Nov(4), Nov(5)) with { Constraint = new GanttConstraint(type, On(type, Nov(day))) },
            Task("z", Nov(2), Nov(13)));
        gantt.Connect(Link("a", "b"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "b"));
        Assert.Equal(expected, path.GetSlack("b"));
        Assert.Equal(expected, path.GetSlack("a"));
    }

    [Fact]
    public void DeadlinesOnDaysOffCountUpToTheWorkingDayBefore()
    {
        var gantt = Create(Task("a", Nov(2), Nov(5)) with { Deadline = F(Nov(7)) }, Task("z", Nov(2), Nov(13)));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal(1, path.GetSlack("a"));
        Assert.Equal(F(Nov(6)), path.GetLateFinish("a"));
    }

    [Fact]
    public void MultipleCriticalPathsOnlyTakeEarlierDeadlines()
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(3)) with { Deadline = F(Nov(9)) },
            Task("b", Nov(2), Nov(5)) with { Deadline = F(Nov(4)) },
            Task("z", Nov(2), Nov(13)));

        var path = gantt.Snapshot.GetCriticalPath(0, true);

        Assert.Equal([0, -1, 0], Slack(path, "a", "b", "z"));
    }

    [Fact]
    public void LateFinishesBeyondTheRangeOfDatesAreLeftOut()
    {
        var last = new DateOnly(9999, 12, 31);
        var gantt = Create(
            Task("d", Nov(2), Nov(6)) with { Deadline = new DateTime(1, 1, 1, 7, 0, 0) },
            Task("f", Nov(2), Nov(6)) with { Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, DateTime.MinValue) },
            new GanttTask { Id = "s", Name = "s", Start = S(last.AddDays(-4)), Finish = F(last), Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.StartNoLaterThan, S(last)) });

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal((null, F(last), F(last)), (path.GetLateFinish("d"), path.GetLateFinish("f"), path.GetLateFinish("s")));
        Assert.True(path.GetSlack("d") < 0);
    }

    private static Gantt Chain()
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(4)),
            Task("b", Nov(5), Nov(6)),
            Task("c", Nov(9), Nov(11)),
            Task("d", Nov(2), Nov(3)),
            Task("e", Nov(4), Nov(5)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        gantt.Connect(Link("d", "c"));
        gantt.ClearHistory();
        return gantt;
    }

    private static double?[] Slack(GanttCriticalPath path, params string[] ids) => [.. ids.Select(path.GetSlack)];

    private static string[] Ids(IEnumerable<GanttTask> tasks) => [.. tasks.Select(static x => x.Id)];

    private static string[] Keys(IEnumerable<GanttDependency> dependencies) => [.. dependencies.Select(static x => $"{x.PredecessorId}>{x.SuccessorId}")];
}
