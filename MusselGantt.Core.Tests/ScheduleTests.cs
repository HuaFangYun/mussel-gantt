namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ScheduleTests
{
    [Fact]
    public void ManualTasksStayAndShowViolations()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual });

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal("s", violation.TaskId);
        Assert.Equal(GanttTaskEnd.Start, violation.End);
        Assert.Equal(S(Nov(5)), violation.Required);
    }

    [Fact]
    public void StartedTasksStay()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Progress = 10 });

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
        Assert.Single(gantt.Snapshot.GetTaskViolations("s"));
    }

    [Fact]
    public void TasksAreNotPulledEarlier()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(10), Nov(11)));

        gantt.Connect(Link("p", "s"));

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ATaskShorterThanAMinuteDoesNotStartAfterTheFinishThatALinkOrAConstraintGivesIt()
    {
        var tiny = TimeSpan.FromSeconds(20);
        var gantt = Create(
            Task("p", Nov(2), Nov(2)),
            new GanttTask { Id = "f", Name = "f", Start = At(Nov(2), 9), Finish = At(Nov(2), 9) + tiny },
            Task("q", Nov(2), Nov(2)) with { Finish = At(Nov(2), 14) },
            new GanttTask { Id = "l", Name = "l", Start = At(Nov(2), 9), Finish = At(Nov(2), 9) + tiny, Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, At(Nov(2), 12)) });

        gantt.Connect(Link("p", "f", GanttDependencyType.FinishToFinish));
        gantt.Connect(Link("q", "l"));

        Assert.Equal((F(Nov(2)), F(Nov(2))), (gantt.Find("f")!.Start, gantt.Find("f")!.Finish));
        Assert.Equal((At(Nov(2), 12), At(Nov(2), 12)), (gantt.Find("l")!.Start, gantt.Find("l")!.Finish));
    }

    [Fact]
    public void ChainsArePushedInOneChange()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(4)), Task("c", Nov(5), Nov(6)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.SetFinish("a", F(Nov(5)));

        var e = Assert.Single(events);
        Assert.Equal(["a", "b", "c"], e.UpdatedTasks.Order(StringComparer.Ordinal));
        Assert.Equal((Nov(6), Nov(6)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "c"));
    }

    [Fact]
    public void TasksWrittenTooEarlyGoToTheEarliestAllowedDay()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(5), Nov(6)));
        gantt.Connect(Link("p", "s"));

        gantt.SetStart("s", S(Nov(2)));

        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void GroupsPushTheirSuccessorsWhenChildrenMove()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("s", Nov(4), Nov(4)));
        gantt.Connect(Link("g", "s"));

        gantt.SetFinish("a", F(Nov(5)));

        Assert.Equal((Nov(2), Nov(5)), DatesOf(gantt, "g"));
        Assert.Equal((Nov(6), Nov(6)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ManualTasksJoinWhenTheyBecomeAuto()
    {
        var gantt = Create(Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual }, Task("q", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "s"));
        gantt.Connect(Link("p", "q"));

        gantt.Replace(gantt.Find("s")! with { Mode = GanttTaskMode.Auto });

        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "q"));
        Assert.Equal("q", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void AutoTasksKeepTheirDatesWhenTheyBecomeManual()
    {
        var gantt = Create(Task("s", Nov(3), Nov(3)));

        gantt.Replace(gantt.Find("s")! with { Mode = GanttTaskMode.Manual });

        Assert.Equal((Nov(3), Nov(3)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ReschedulingMovesEveryMovableTask()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)), Task("m", Nov(3), Nov(3)) with { Mode = GanttTaskMode.Manual }], [Link("p", "s"), Link("p", "m")]);
        Assert.Equal(2, gantt.Snapshot.Violations.Length);

        gantt.Reschedule();

        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
        Assert.Equal("m", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void GroupsSpanTheirDescendants()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(4), "g"), Task("b", Nov(9), Nov(9), "g") with { Mode = GanttTaskMode.Manual }, Milestone("m", Nov(12), "g"));

        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "g"));
    }

    [Fact]
    public void GroupProgressIsWeightedByDuration()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g") with { Progress = 50 }, Task("b", Nov(4), Nov(9), "g") with { Progress = 25 });

        Assert.Equal(33, gantt.Find("g")!.Progress);
        Assert.Equal(33, gantt.Snapshot.Progress);
    }

    [Fact]
    public void ShortWorkingDaysWeighLessInTheProgressOfAGroup()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar { WeekDays = [new() { Day = DayOfWeek.Saturday, WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }, .. Off(DayOfWeek.Sunday)] });
        gantt.Add(Task("g", Nov(7), Nov(7)));
        gantt.Add(Task("a", Nov(7), Nov(7), "g") with { Finish = At(Nov(7), 12), Progress = 100 });
        gantt.Add(Task("b", Nov(9), Nov(9), "g"));

        Assert.Equal((1, 1), (gantt.Snapshot.GetDuration("a"), gantt.Snapshot.GetDuration("b")));
        Assert.Equal(33, gantt.Find("g")!.Progress);
        Assert.Equal(33, gantt.Snapshot.Progress);
    }

    [Fact]
    public void TasksWithLongWorkingDaysWeighMoreInTheProgressOfAGroup()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([new() { Id = "project" }, new() { Id = "all", WorkingTimes = [new(TimeSpan.Zero, TimeSpan.FromHours(24))], WeekDays = [] }], "project");
        gantt.Add(Task("g", Nov(2), Nov(2)));
        gantt.Add(Task("a", Nov(2), Nov(2), "g") with { Start = At(Nov(2), 0), Finish = At(Nov(3), 0), CalendarId = "all", Progress = 100 });
        gantt.Add(Task("b", Nov(2), Nov(2), "g"));

        Assert.Equal((1, 1), (gantt.Snapshot.GetDuration("a"), gantt.Snapshot.GetDuration("b")));
        Assert.Equal(75, gantt.Find("g")!.Progress);
        Assert.Equal(75, gantt.Snapshot.Progress);
    }

    [Fact]
    public void GroupsAreNotDoneUntilEveryTaskIsDone()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g") with { Progress = 99 }, Task("b", Nov(3), Nov(3), "g") with { Progress = 100 });

        Assert.Equal(99, gantt.Find("g")!.Progress);
    }

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(100, 0, 0)]
    public void GroupsOfMilestonesAreDoneOnlyWhenAllAre(int first, int second, int expected)
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Milestone("a", Nov(2), "g") with { Progress = first }, Milestone("b", Nov(3), "g") with { Progress = second });

        Assert.Equal(expected, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void NestedGroupsAggregate()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("h", Nov(2), Nov(2), "g"), Task("a", Nov(3), Nov(4), "h"), Task("b", Nov(10), Nov(11), "g"));

        gantt.SetFinish("a", F(Nov(12)));

        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "h"));
        Assert.Equal((Nov(3), Nov(12)), DatesOf(gantt, "g"));
    }

    [Fact]
    public void AGroupMovedUnderAnotherTaskGivesItItsDatesAndProgress()
    {
        var gantt = Create(Task("h", Nov(10), Nov(10)), Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(4), "g") with { Progress = 50 }, Task("b", Nov(5), Nov(6), "g"));

        gantt.Move("g", "h");

        var group = gantt.Find("h")!;
        Assert.Equal((S(Nov(3)), F(Nov(6)), 25), (group.Start, group.Finish, group.Progress));
    }

    [Fact]
    public void GroupsWithoutChildrenKeepTheirLastValues()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(5), "g") with { Progress = 40 });

        gantt.Delete(["a"]);

        var group = gantt.Find("g")!;
        Assert.Equal((S(Nov(3)), F(Nov(5)), 40), (group.Start, group.Finish, group.Progress));
        gantt.SetProgress("g", 50);
        Assert.Equal(50, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void ShiftingGroupsMovesEveryDescendant()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(5), Nov(6), "g") with { Mode = GanttTaskMode.Manual, Progress = 30 }, Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("g", "s"));

        gantt.Shift("g", 2);

        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ChangingTheCalendarKeepsDurationsOfAutoTasks()
    {
        var gantt = Create(Task("a", Nov(2), Nov(6)), Task("m", Nov(2), Nov(6)) with { Mode = GanttTaskMode.Manual }, Milestone("x", Nov(4)), Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("a", "s"));

        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(4), Kind = GanttDayKind.NonWorking }] });

        Assert.Equal((Nov(2), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "m"));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "x"));
        Assert.Equal((Nov(10), Nov(10)), DatesOf(gantt, "s"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADayOffShowsTheViolationsOfTasksThatStay(bool update)
    {
        var gantt = Create(Task("p", Nov(2), Nov(2)), Task("s", Nov(4), Nov(4)) with { Mode = GanttTaskMode.Manual });
        gantt.Connect(Link("p", "s", lag: 1));
        Assert.Empty(gantt.Snapshot.Violations);
        var calendar = gantt.Snapshot.Calendar with { Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking }] };

        using (update ? gantt.BeginUpdate() : null)
        {
            gantt.SetCalendar(calendar);
        }

        Assert.Equal("s", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void TasksShorterThanAMinuteNeverFinishBeforeTheyStart()
    {
        var gantt = Create(Task("p", Nov(2), Nov(2)), Task("s", Nov(2), Nov(2)), Task("t", Nov(2), Nov(2)));
        gantt.SetDates("s", S(Nov(2)), S(Nov(2)).AddSeconds(20));

        gantt.Connect(Link("p", "s"));
        gantt.SetDuration("t", 0.001);
        gantt.Replace(gantt.Find("s")! with { Name = "x" });

        Assert.Equal((S(Nov(3)), S(Nov(3))), (gantt.Find("s")!.Start, gantt.Find("s")!.Finish));
        Assert.Equal((S(Nov(2)), S(Nov(2))), (gantt.Find("t")!.Start, gantt.Find("t")!.Finish));
    }

    [Fact]
    public void CyclesAreRejected()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("c", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a", GanttDependencyType.StartToStart)));
        Assert.Equal(2, gantt.Snapshot.Dependencies.Length);
    }

    [Fact]
    public void CyclesThroughGroupsAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("h", Nov(3), Nov(3)), Task("b", Nov(3), Nov(3), "h"));
        gantt.Connect(Link("g", "h"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a")));
    }

    [Fact]
    public void MovesThatMakeCyclesAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("x", Nov(3), Nov(3)), Task("y", Nov(4), Nov(4)));
        gantt.Connect(Link("g", "x"));
        gantt.Connect(Link("x", "y"));
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.Move("y", "g"));
        Assert.Same(before, gantt.Snapshot);
    }

    [Fact]
    public void DependenciesBetweenAncestorsAndDescendantsAreRejected()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "g"), Task("x", Nov(3), Nov(3)));
        gantt.Connect(Link("x", "a"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("g", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "g")));
        Assert.Throws<GanttException>(() => gantt.Move("g", "x"));
    }

    [Fact]
    public void OnlyOneDependencyLinksTwoTasks()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));
        gantt.Connect(Link("a", "b"));

        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "b", GanttDependencyType.StartToStart)));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("b", "a")));
        Assert.Throws<GanttException>(() => gantt.Connect(Link("a", "a")));
    }

    [Fact]
    public void PredecessorsAreReplacedTogether()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)), Task("c", Nov(4), Nov(4)), Task("s", Nov(2), Nov(2)));
        gantt.Connect(Link("a", "s"));
        gantt.Connect(Link("b", "s"));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        gantt.SetPredecessors("s", [Link("b", "s", GanttDependencyType.StartToStart), Link("c", "s")]);

        var e = Assert.Single(events);
        Assert.Equal([new GanttDependencyKey("a", "s")], e.DeletedDependencies);
        Assert.Equal([new GanttDependencyKey("c", "s")], e.AddedDependencies);
        Assert.Equal(GanttChangeParts.Type, e.GetDependencyChanges(new GanttDependencyKey("b", "s")));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void ViolationsOfGroupSuccessorsAreFoundForEachDescendant()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(4)), Task("g", Nov(2), Nov(2)), Task("a", Nov(3), Nov(3), "g"), Task("b", Nov(9), Nov(9), "g")], [Link("p", "g")]);

        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal("a", violation.TaskId);
        Assert.Equal(new GanttDependencyKey("p", "g"), violation.Dependency!.Key);
    }

    [Fact]
    public void ViolationsOfOneTaskMatchTheWholeList()
    {
        var gantt = Unscheduled(
            [
                Task("p", Nov(2), Nov(6)),
                Task("q", Nov(2), Nov(9)),
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(3), Nov(3), "g") with { Mode = GanttTaskMode.Manual },
                Task("h", Nov(3), Nov(3), "g"),
                Task("b", Nov(4), Nov(4), "h") with { Mode = GanttTaskMode.Manual },
                Task("c", Nov(20), Nov(20), "h"),
                Task("s", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }
            ],
            [Link("p", "g"), Link("q", "h", GanttDependencyType.StartToStart, 3), Link("p", "b"), Link("q", "s", GanttDependencyType.FinishToFinish), Link("a", "s")]);
        var snapshot = gantt.Snapshot;

        foreach (var task in snapshot.Tasks)
        {
            Assert.Equal([.. snapshot.Violations.Where(x => x.TaskId == task.Id)], snapshot.GetTaskViolations(task.Id));
        }

        foreach (var link in snapshot.Index.Links.Links)
        {
            Assert.Equal(snapshot.Violations.Any(x => x.Dependency?.Key == link.Dependency.Key), snapshot.IsViolated(link));
        }

        Assert.Equal(["a:pg", "b:pb", "b:pg", "b:qh", "s:as", "s:qs"], snapshot.Violations.Select(static x => $"{x.TaskId}:{x.Dependency!.PredecessorId}{x.Dependency.SuccessorId}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FinishBoundViolationsPointToTheFinish()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(6)), Task("s", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual }], [Link("p", "s", GanttDependencyType.FinishToFinish)]);

        var violation = Assert.Single(gantt.Snapshot.Violations);
        Assert.Equal(GanttTaskEnd.Finish, violation.End);
        Assert.Equal(F(Nov(6)), violation.Required);
    }

    [Fact]
    public void PushesGoOnlyFromTasksThatChanged()
    {
        var gantt = Unscheduled([Task("a", Nov(2), Nov(3)), Task("b", Nov(10), Nov(11)), Task("c", Nov(9), Nov(9))], [Link("a", "b"), Link("b", "c")]);

        gantt.SetFinish("a", F(Nov(4)));

        Assert.Equal((Nov(10), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(9), Nov(9)), DatesOf(gantt, "c"));
        Assert.Single(gantt.Snapshot.GetTaskViolations("c"));

        gantt.SetFinish("a", F(Nov(10)));

        Assert.Equal((Nov(11), Nov(12)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(13), Nov(13)), DatesOf(gantt, "c"));
    }

    [Fact]
    public void GroupProgressFollowsDurationsInsideUnchangedSubgroups()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("h", Nov(2), Nov(2), "g"),
            Task("a", Nov(2), Nov(3), "h"),
            Task("a2", Nov(2), Nov(13), "h"),
            Task("b", Nov(2), Nov(3), "g") with { Progress = 50 });
        Assert.Equal(7, gantt.Find("g")!.Progress);

        gantt.SetDuration("a", 6);

        Assert.Equal((Nov(2), Nov(13)), DatesOf(gantt, "h"));
        Assert.Equal(0, gantt.Find("h")!.Progress);
        Assert.Equal(5, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void WritesLeaveTheScheduleSettled()
    {
        DateOnly[] days = [Nov(2), Nov(3), Nov(4), Nov(5), Nov(6), Nov(9), Nov(10), Nov(11), Nov(12), Nov(13), Nov(16), Nov(17), Nov(18), Nov(19), Nov(20)];
        GanttDependencyType[] types = [GanttDependencyType.FinishToStart, GanttDependencyType.StartToStart, GanttDependencyType.FinishToFinish, GanttDependencyType.StartToFinish];
        for (var seed = 1; seed <= 30; seed++)
        {
            var state = (ulong)seed;
            var tasks = new List<GanttTask>();
            for (var i = 0; i < 30; i++)
            {
                var id = $"t{i}";
                var parentId = (i % 6) != 0 ? $"t{i - (i % 6)}" : (i > 0) && (Next(2) == 0) ? $"t{i - 6}" : null;
                var first = Next(days.Length);
                var last = Math.Min(days.Length - 1, first + Next(3));
                var task = ((i % 6) != 0) && (Next(10) == 0) ? Milestone(id, days[first], parentId) : Task(id, days[first], days[last], parentId);
                tasks.Add(task with
                {
                    Mode = Next(6) switch { 0 => GanttTaskMode.Manual, 1 => GanttTaskMode.AsSoonAsPossible, _ => GanttTaskMode.Auto },
                    Progress = Next(5) == 0 ? 50 : 0
                });
            }

            var gantt = Create([.. tasks]);
            for (var i = 0; i < 40; i++)
            {
                var from = Next(29);
                var link = Link($"t{from}", $"t{from + 1 + Next(29 - from)}", types[Next(types.Length)], Next(4) == 0 ? Next(3) - 1 : 0, Next(2) == 0 ? GanttLagUnit.WorkingDays : GanttLagUnit.CalendarDays);
                Try(() => gantt.Connect(link));
            }

            gantt.Reschedule();
            for (var step = 0; step < 40; step++)
            {
                var id = $"t{Next(30)}";
                var day = days[Next(days.Length)];
                var operation = Next(6);
                var amount = Next(1000);
                Try(() =>
                {
                    switch (operation)
                    {
                        case 0:
                            gantt.SetStart(id, S(day));
                            break;
                        case 1:
                            gantt.SetFinish(id, F(day));
                            break;
                        case 2:
                            gantt.SetDuration(id, 1 + (amount % 4));
                            break;
                        case 3:
                            gantt.SetProgress(id, (amount % 3) * 50);
                            break;
                        case 4:
                            gantt.Shift(id, (amount % 5) - 2);
                            break;
                        default:
                            if (!gantt.Snapshot.Dependencies.IsEmpty)
                            {
                                var key = gantt.Snapshot.Dependencies[amount % gantt.Snapshot.Dependencies.Length].Key;
                                gantt.Disconnect(key.PredecessorId, key.SuccessorId);
                            }

                            break;
                    }
                });

                var updated = new List<string>();
                void Collect(object? sender, GanttChangedEventArgs e) => updated.AddRange(e.UpdatedTasks);
                gantt.Changed += Collect;
                gantt.Reschedule();
                gantt.Changed -= Collect;
                Assert.True(updated.Count == 0, $"seed {seed}, step {step}, operation {operation} on {id}: {String.Join(", ", updated)}");
            }

            int Next(int bound)
            {
                state = (state * 6364136223846793005UL) + 1442695040888963407UL;
                return (int)((state >> 33) % (ulong)bound);
            }
        }

        static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (GanttException)
            {
            }
        }
    }
}
