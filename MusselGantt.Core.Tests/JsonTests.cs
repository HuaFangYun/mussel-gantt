namespace MusselGantt;

using System.Text;
using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class JsonTests
{
    [Fact]
    public void SavedChartsAreReadBackUnchanged()
    {
        var gantt = Rich();
        var copy = new Gantt { DataType = TestJsonContext.Default.TestPayload };

        var issues = copy.LoadJson(gantt.ToJson());

        Assert.Empty(issues);
        Assert.True(SnapshotContent.Same(gantt.Snapshot, copy.Snapshot));
    }

    [Fact]
    public void StreamsCarryTheSameJson()
    {
        var gantt = Rich();
        using var stream = new MemoryStream();
        gantt.Save(stream);
        stream.Position = 0;
        var copy = new Gantt { DataType = TestJsonContext.Default.TestPayload };

        copy.Load(stream);

        Assert.Equal(gantt.ToJson(), copy.ToJson());
    }

    [Fact]
    public async Task StreamsCanBeUsedAsynchronously()
    {
        var gantt = Rich();
        using var stream = new MemoryStream();
        await gantt.SaveAsync(stream, TestContext.Current.CancellationToken);
        stream.Position = 0;
        var copy = new Gantt { DataType = TestJsonContext.Default.TestPayload };

        await copy.LoadAsync(stream, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(gantt.ToJson(), copy.ToJson());
    }

    [Fact]
    public void DefaultsAndGroupValuesAreLeftOut()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(4)));
        gantt.Connect(Link("a", "b"));

        var json = gantt.ToJson();

        Assert.Equal(
            """{"format":"mussel-gantt","version":4,"tasks":[{"id":"g","name":"g"},{"id":"a","name":"a","start":"2026-11-02T08:00","finish":"2026-11-03T17:00","parent":"g"},{"id":"b","name":"b","start":"2026-11-04T08:00","finish":"2026-11-04T17:00"}],"dependencies":[{"predecessor":"a","successor":"b"}],"resources":[]}""",
            json);
    }

    [Fact]
    public void ValuesAreWrittenWithoutTheLanguage()
    {
        var json = Rich().ToJson();

        Assert.Contains("\"kind\":\"milestone\"", json, StringComparison.Ordinal);
        Assert.Contains("\"mode\":\"manual\"", json, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"SS\",\"lag\":2,\"unit\":\"ed\"", json, StringComparison.Ordinal);
        Assert.Contains("\"weekDays\":[{\"day\":\"friday\",\"workingTimes\":[]},{\"day\":\"saturday\",\"workingTimes\":[]}]", json, StringComparison.Ordinal);
        Assert.Contains("{\"date\":\"2026-11-03\",\"kind\":\"nonWorking\",\"name\":\"Holiday\"}", json, StringComparison.Ordinal);
        Assert.Contains("\"statusDate\":\"2026-11-04T17:00\"", json, StringComparison.Ordinal);
        Assert.Contains("\"data\":{\"code\":\"X1\",\"count\":3}", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"format":"other","version":1}""")]
    [InlineData("""{"format":"mussel-gantt"}""")]
    [InlineData("""{"format":"mussel-gantt","version":0}""")]
    [InlineData("""{"format":"mussel-gantt","version":5}""")]
    public void DocumentsThatAreNotChartsThrowWithoutChange(string json)
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.LoadJson(json));
        Assert.Same(before, gantt.Snapshot);
    }

    [Fact]
    public void LoadingReplacesTheChartWithoutScheduling()
    {
        var gantt = Create(Task("old", Nov(2), Nov(2)));
        gantt.SetProgress("old", 10);
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);

        var issues = gantt.LoadJson(
            """
            {"format":"mussel-gantt","version":1,"tasks":[
              {"id":"p","start":"2026-11-02","finish":"2026-11-04"},
              {"id":"g"},
              {"id":"a","start":"2026-11-03","finish":"2026-11-03","parent":"g","progress":50},
              {"id":"b","start":"2026-11-05","finish":"2026-11-06","parent":"g"}],
             "dependencies":[{"predecessor":"p","successor":"g"}],
             "extra":true}
            """);

        Assert.Empty(issues);
        Assert.Null(gantt.Find("old"));
        Assert.False(gantt.CanUndo);
        Assert.False(gantt.IsModified);
        var e = Assert.Single(events);
        Assert.True(e.IsReset);
        Assert.Equal(GanttChangeOrigin.Load, e.Origin);
        Assert.Equal((Nov(3), Nov(6)), DatesOf(gantt, "g"));
        Assert.Equal(16, gantt.Find("g")!.Progress);
        Assert.Equal("a", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void TasksThatBreakTheRulesAreFixed()
    {
        var issues = Load(
            """
            {"format":"mussel-gantt","version":1,"tasks":[
              {"id":"a","start":"2026-11-02","finish":"2026-11-02"},
              {"id":"a","start":"2026-11-03","finish":"2026-11-03"},
              {"id":"orphan","start":"2026-11-02","finish":"2026-11-02","parent":"missing"},
              {"id":"x","start":"2026-11-02","finish":"2026-11-02","parent":"y"},
              {"id":"y","start":"2026-11-02","finish":"2026-11-02","parent":"x"},
              {"id":"m","kind":"milestone","start":"2026-11-02","finish":"2026-11-02"},
              {"id":"c","start":"2026-11-02","finish":"2026-11-02","parent":"m"},
              {"id":"undated","start":"2026-11-02"},
              {"id":"bad","start":"2026-13-40","finish":"2026-11-02"},
              {"id":"late","start":"2026-11-05","finish":"2026-11-02"},
              {"id":"milestone","kind":"milestone","start":"2026-11-05","finish":"2026-11-06"},
              {"id":"over","start":"2026-11-02","finish":"2026-11-02","progress":150},
              {"id":"part","start":"2026-11-02","finish":"2026-11-02","progress":12.5},
              null]}
            """,
            out var gantt);

        Assert.Equal(
            [
                (GanttIssueKind.DuplicateId, "a"),
                (GanttIssueKind.InvalidParent, "orphan"),
                (GanttIssueKind.InvalidParent, "x"),
                (GanttIssueKind.MissingDates, "undated"),
                (GanttIssueKind.MissingDates, "bad"),
                (GanttIssueKind.MilestoneWithChildren, "m"),
                (GanttIssueKind.InvalidFinish, "late"),
                (GanttIssueKind.InvalidFinish, "milestone"),
                (GanttIssueKind.InvalidProgress, "over"),
                (GanttIssueKind.InvalidProgress, "part")
            ],
            issues.Select(static x => (x.Kind, x.TaskId!)));
        Assert.All(issues, static x => Assert.Equal(GanttIssueSeverity.Error, x.Severity));
        Assert.Equal(S(Nov(2)), gantt.Find("a")!.Start);
        Assert.Null(gantt.Find("orphan")!.ParentId);
        Assert.Null(gantt.Find("x")!.ParentId);
        Assert.Equal("x", gantt.Find("y")!.ParentId);
        Assert.Equal(GanttTaskKind.Task, gantt.Find("m")!.Kind);
        Assert.Null(gantt.Find("undated"));
        Assert.Null(gantt.Find("bad"));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "late"));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "milestone"));
        Assert.Equal(100, gantt.Find("over")!.Progress);
        Assert.Equal(12, gantt.Find("part")!.Progress);
    }

    [Fact]
    public void GroupsWithoutDatedChildrenAreLeftOut()
    {
        var issues = Load(
            """
            {"format":"mussel-gantt","version":1,"tasks":[
              {"id":"g"},
              {"id":"a","parent":"g"}]}
            """,
            out var gantt);

        Assert.Equal([(GanttIssueKind.MissingDates, "a"), (GanttIssueKind.MissingDates, "g")], issues.Select(static x => (x.Kind, x.TaskId)));
        Assert.Empty(gantt.Snapshot.Tasks);
    }

    [Fact]
    public void DependenciesThatBreakTheRulesAreLeftOut()
    {
        var issues = Load(
            """
            {"format":"mussel-gantt","version":1,"tasks":[
              {"id":"g"},
              {"id":"a","start":"2026-11-02","finish":"2026-11-02","parent":"g"},
              {"id":"b","start":"2026-11-03","finish":"2026-11-03"},
              {"id":"c","start":"2026-11-04","finish":"2026-11-04"},
              {"id":"d","start":"2026-11-05","finish":"2026-11-05"}],
             "dependencies":[
              {"predecessor":"a","successor":"missing"},
              {"predecessor":"b","successor":"b"},
              {"predecessor":"g","successor":"a"},
              {"predecessor":"b","successor":"c","type":"XX"},
              {"predecessor":"b","successor":"c","unit":"w"},
              {"predecessor":"b","successor":"c"},
              {"predecessor":"c","successor":"b"},
              {"predecessor":"c","successor":"g","type":"FF"},
              {"predecessor":"c","successor":"a"},
              {"predecessor":"a","successor":"c"},
              {"predecessor":"c","successor":"d","lag":20000},
              {"predecessor":"a","successor":"b"},
              null]}
            """,
            out var gantt);

        Assert.Equal(
            [
                (GanttIssueKind.InvalidDependency, new GanttDependencyKey("a", "missing")),
                (GanttIssueKind.InvalidDependency, new GanttDependencyKey("b", "b")),
                (GanttIssueKind.InvalidDependency, new GanttDependencyKey("g", "a")),
                (GanttIssueKind.InvalidDependency, new GanttDependencyKey("b", "c")),
                (GanttIssueKind.InvalidDependency, new GanttDependencyKey("b", "c")),
                (GanttIssueKind.DuplicateDependency, new GanttDependencyKey("c", "b")),
                (GanttIssueKind.GroupSuccessor, new GanttDependencyKey("c", "g")),
                (GanttIssueKind.DuplicateDependency, new GanttDependencyKey("a", "c")),
                (GanttIssueKind.LagOutOfRange, new GanttDependencyKey("c", "d")),
                (GanttIssueKind.Cycle, new GanttDependencyKey("a", "b"))
            ],
            issues.Select(static x => (x.Kind, x.Dependency!.Value)));
        Assert.Equal([new GanttDependencyKey("b", "c"), new GanttDependencyKey("c", "a"), new GanttDependencyKey("c", "d")], gantt.Snapshot.Dependencies.Select(static x => x.Key));
        Assert.Equal(new GanttLag(9999), gantt.Snapshot.Dependencies[2].Lag);
    }

    [Fact]
    public void LagsOutOfRangeAreLimited()
    {
        Load(
            """
            {"format":"mussel-gantt","version":1,"tasks":[
              {"id":"a","start":"2026-11-02","finish":"2026-11-02"},
              {"id":"b","start":"2026-11-03","finish":"2026-11-03"}],
             "dependencies":[{"predecessor":"a","successor":"b","lag":-20000,"unit":"ed"}]}
            """,
            out var gantt);

        Assert.Equal(new GanttLag(-9999, GanttLagUnit.CalendarDays), gantt.Snapshot.Dependencies[0].Lag);
    }

    [Fact]
    public void AssignmentsColorsAndCalendarsAreFixed()
    {
        var issues = Load(
            """
            {"format":"mussel-gantt","version":1,
             "resources":[{"id":"r","name":"Ann","color":"javascript:x"},{"id":"r"},null],
             "tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02","color":"url(x)","resources":["r","missing","r",null]}],
             "calendar":{"nonWorkingDays":["sunday","monday","tuesday","wednesday","thursday","friday","saturday"],
               "days":[{"date":"2026-11-03","kind":"nonWorking"},{"date":"2026-11-03","kind":"working"},{"date":"bad"},null]}}
            """,
            out var gantt);

        Assert.Equal(
            [
                (GanttIssueSeverity.Error, GanttIssueKind.InvalidCalendar),
                (GanttIssueSeverity.Warning, GanttIssueKind.InvalidColor),
                (GanttIssueSeverity.Error, GanttIssueKind.DuplicateId),
                (GanttIssueSeverity.Error, GanttIssueKind.InvalidAssignment),
                (GanttIssueSeverity.Error, GanttIssueKind.InvalidAssignment),
                (GanttIssueSeverity.Warning, GanttIssueKind.InvalidColor)
            ],
            issues.Select(static x => (x.Severity, x.Kind)));
        Assert.Null(gantt.Snapshot.FindResource("r")!.Color);
        Assert.Equal(["r"], gantt.Find("a")!.Assignments.Select(static x => x.ResourceId));
        Assert.Null(gantt.Find("a")!.Color);
        Assert.Equal([DayOfWeek.Sunday, DayOfWeek.Saturday], gantt.Snapshot.Calendar.WeekDays.Where(static x => x.WorkingTimes.IsEmpty).Select(static x => x.Day).Order());
        Assert.Equal(GanttDayKind.NonWorking, Assert.Single(gantt.Snapshot.Calendar.Days).Kind);
    }

    [Fact]
    public void UnreadableDataStaysAsJson()
    {
        var gantt = new Gantt { DataType = TestJsonContext.Default.TestPayload };

        var issues = gantt.LoadJson("""{"format":"mussel-gantt","version":1,"tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02","data":{"code":5}}]}""");

        var issue = Assert.Single(issues);
        Assert.Equal((GanttIssueSeverity.Warning, GanttIssueKind.UnreadableData, "a"), (issue.Severity, issue.Kind, issue.TaskId));
        Assert.IsType<JsonElement>(gantt.Find("a")!.Data);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OlderVersionsAreReadAndSavedAsVersionFour(int version)
    {
        var gantt = new Gantt();

        var issues = gantt.LoadJson($$"""{"format":"mussel-gantt","version":{{version}},"tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02"}]}""");

        Assert.Empty(issues);
        Assert.StartsWith("""{"format":"mussel-gantt","version":4,"tasks":[{"id":"a","start":"2026-11-02T08:00","finish":"2026-11-02T17:00"}""", gantt.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void ConstraintsAndModesAreWrittenAndRead()
    {
        var gantt = Create(
            Task("a", Nov(2), Nov(4)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(2))) },
            Milestone("m", Nov(6)) with { Mode = GanttTaskMode.AsSoonAsPossible, Constraint = new GanttConstraint(GanttConstraintType.MustFinishOn, F(Nov(6))) });

        var json = gantt.ToJson();
        var loaded = new Gantt();
        var issues = loaded.LoadJson(json);

        Assert.Contains("\"finish\":\"2026-11-04T17:00\",\"constraint\":{\"type\":\"startNoEarlierThan\",\"date\":\"2026-11-02T08:00\"}", json, StringComparison.Ordinal);
        Assert.Contains("\"mode\":\"asSoonAsPossible\",\"constraint\":{\"type\":\"mustFinishOn\",\"date\":\"2026-11-06T17:00\"}", json, StringComparison.Ordinal);
        Assert.Empty(issues);
        Assert.Equal(gantt.Snapshot.Tasks, loaded.Snapshot.Tasks);
    }

    [Fact]
    public void EveryConstraintTypeIsReadBack()
    {
        var types = Enum.GetValues<GanttConstraintType>();
        var gantt = Create([.. types.Select(static (x, i) => Task($"t{i}", Nov(2), Nov(2)) with { Constraint = new GanttConstraint(x, On(x, Nov(2))) })]);
        var loaded = new Gantt();

        loaded.LoadJson(gantt.ToJson());

        Assert.Equal(types, loaded.Snapshot.Tasks.Select(static x => x.Constraint!.Value.Type));
    }

    [Fact]
    public void UnreadableConstraintsAreLeftOut()
    {
        var issues = Load(
            """{"format":"mussel-gantt","version":3,"tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02","constraint":{"type":"SNET","date":"2026-11-02"}},{"id":"b","start":"2026-11-02","finish":"2026-11-02","constraint":{"type":"mustStartOn"}},{"id":"c","start":"2026-11-02","finish":"2026-11-02","constraint":{"type":"MUSTSTARTON","date":"2026-11-02"}}]}""",
            out var gantt);

        Assert.Equal([(GanttIssueSeverity.Warning, GanttIssueKind.InvalidConstraint, "a"), (GanttIssueSeverity.Warning, GanttIssueKind.InvalidConstraint, "b")], issues.Select(static x => (x.Severity, x.Kind, x.TaskId)));
        Assert.Null(gantt.Find("a")!.Constraint);
        Assert.Null(gantt.Find("b")!.Constraint);
        Assert.Equal(new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(2))), gantt.Find("c")!.Constraint);
    }

    [Fact]
    public void GroupsKeepTheirConstraintsThroughJson()
    {
        var gantt = Create(Task("g", Nov(2), Nov(4)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(2))) });
        gantt.Add(Task("a", Nov(2), Nov(3), "g"));
        var loaded = new Gantt();

        var issues = loaded.LoadJson(gantt.ToJson());

        Assert.Empty(issues);
        Assert.Equal(new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(2))), loaded.Find("g")!.Constraint);
    }

    [Fact]
    public void UnreadableDeadlinesAreLeftOut()
    {
        var issues = Load(
            """{"format":"mussel-gantt","version":2,"tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02","deadline":"2026-11-06"},{"id":"b","start":"2026-11-02","finish":"2026-11-02","deadline":"11/6"}]}""",
            out var gantt);

        var issue = Assert.Single(issues);
        Assert.Equal((GanttIssueSeverity.Warning, GanttIssueKind.InvalidDeadline, "b"), (issue.Severity, issue.Kind, issue.TaskId));
        Assert.Equal(F(Nov(6)), gantt.Find("a")!.Deadline);
        Assert.Null(gantt.Find("b")!.Deadline);
        Assert.Contains("\"finish\":\"2026-11-02T17:00\",\"deadline\":\"2026-11-06T17:00\"", gantt.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void DataWithoutATypeStaysAsJson()
    {
        var gantt = new Gantt();
        const string json = """{"format":"mussel-gantt","version":4,"tasks":[{"id":"a","start":"2026-11-02T08:00","finish":"2026-11-02T17:00","data":{"any":[1,2]}}],"dependencies":[],"resources":[]}""";

        gantt.LoadJson(json);

        Assert.IsType<JsonElement>(gantt.Find("a")!.Data);
        Assert.Equal(json, gantt.ToJson());
    }

    [Fact]
    public void IssuesAreWrittenInTheLanguage()
    {
        using var scope = new UiCultureScope("ja-JP");
        var gantt = new Gantt();

        var issues = gantt.LoadJson("""{"format":"mussel-gantt","version":1,"tasks":[{"id":"a"}]}""");

        Assert.Equal("タスク「a」の日付を読み取れないため、タスクを除外しました", Assert.Single(issues).Message);
    }

    private static ImmutableArray<GanttIssue> Load(string json, out Gantt gantt)
    {
        gantt = new Gantt();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return gantt.Load(stream);
    }

    private static Gantt Rich()
    {
        var gantt = new Gantt { DataType = TestJsonContext.Default.TestPayload };
        gantt.SetCalendar(new GanttCalendar
        {
            WeekDays = Off(DayOfWeek.Friday, DayOfWeek.Saturday),
            Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Holiday" }, new GanttCalendarDay { Date = Nov(6), Kind = GanttDayKind.Working, Color = "#00ff00" }]
        });
        gantt.Add(new GanttResource { Id = "r1", Name = "Ann", Color = "tomato" });
        gantt.Add(new GanttResource { Id = "r2", Name = "Ben" });
        gantt.Add(Task("g", Nov(2), Nov(2)) with { Color = "#1a73e8", Notes = "Phase\nOne", Deadline = F(Nov(12)) });
        gantt.Add(Task("a", Nov(2), Nov(4), "g") with { Progress = 40, Assignments = [new("r2"), new("r1")], Data = new TestPayload("X1", 3) });
        gantt.Add(Task("b", Nov(5), Nov(9), "g") with { Mode = GanttTaskMode.Manual, Deadline = F(Nov(6)) });
        gantt.Add(Milestone("m", Nov(10)));
        gantt.Connect(Link("a", "b", GanttDependencyType.StartToStart, 2, GanttLagUnit.CalendarDays));
        gantt.Connect(Link("g", "m", lag: -1));
        gantt.SetStatusDate(F(Nov(4)));
        return gantt;
    }
}
