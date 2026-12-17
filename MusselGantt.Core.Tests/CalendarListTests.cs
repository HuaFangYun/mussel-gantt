namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class CalendarListTests
{
    private static readonly GanttCalendar Company = new() { Id = "company", Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking }] };

    private static readonly GanttCalendar Weekend = new()
    {
        Id = "weekend",
        BaseCalendarId = "company",
        WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Saturday, WorkingTimes = [Hours(9, 15)] }]
    };

    private static readonly GanttCalendar MonToWed = new() { Id = "monToWed", WeekDays = Off(DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday) };

    private static readonly GanttCalendar ThuFri = new() { Id = "thuFri", WeekDays = Off(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Saturday, DayOfWeek.Sunday) };

    private static readonly GanttCalendar WeekendOnly = new() { Id = "weekendOnly", WeekDays = Off(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday) };

    private static readonly GanttCalendar SevenDays = new() { Id = "seven", WeekDays = [] };

    private static readonly GanttCalendar Late = new() { Id = "late", WorkingTimes = [Hours(13, 22)] };

    [Fact]
    public void ACalendarTakesWhatItDoesNotChangeFromItsBase()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, Weekend], "company");
        gantt.Add(Task("a", Nov(6), Nov(9)) with { CalendarId = "weekend" });
        gantt.Add(Task("b", Nov(2), Nov(4)) with { CalendarId = "weekend" });
        gantt.Add(Task("c", Nov(6), Nov(9)));
        var snapshot = gantt.Snapshot;

        Assert.Equal((3, 2, 2), (snapshot.GetDuration("a"), snapshot.GetDuration("b"), snapshot.GetDuration("c")));
        Assert.Equal(TimeSpan.FromHours(22), snapshot.GetWorkingTime("a"));
        Assert.Equal(["company", "weekend"], snapshot.Calendars.Select(static x => x.Id));
        Assert.Equal("company", snapshot.Calendar.Id);
        Assert.Equal(Weekend, snapshot.FindCalendar("weekend"));
        Assert.Null(snapshot.FindCalendar("night"));
    }

    [Fact]
    public void TasksWithoutACalendarAndUnknownCalendarsCountInTheProjectCalendar()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, MonToWed], "monToWed");
        gantt.Add(Task("a", Nov(2), Nov(9)));
        gantt.Add(Task("b", Nov(2), Nov(9)) with { CalendarId = "night" });

        Assert.Equal((4, 4), (gantt.Snapshot.GetDuration("a"), gantt.Snapshot.GetDuration("b")));
        Assert.False(gantt.Snapshot.IsWorkingDay(Nov(5)));

        gantt.SetCalendar(Company with { Days = [] });

        Assert.Equal(["company", "monToWed"], gantt.Snapshot.Calendars.Select(static x => x.Id));
        Assert.Equal("company", gantt.Snapshot.Calendar.Id);
        Assert.Empty(gantt.Snapshot.Calendar.Days);
    }

    [Fact]
    public void WrongListsOfCalendarsAreRefused()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, Weekend], "company");
        var before = gantt.Snapshot;
        GanttCalendar[] allOff = [Company, new() { Id = "off", BaseCalendarId = "company", WeekDays = Off(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday) }];

        Assert.Throws<GanttException>(() => gantt.SetCalendars([Company with { Id = string.Empty }], string.Empty));
        Assert.Throws<GanttException>(() => gantt.SetCalendars([Company, Company], "company"));
        Assert.Throws<GanttException>(() => gantt.SetCalendars([Company], "night"));
        Assert.Throws<GanttException>(() => gantt.SetCalendars([Weekend], "weekend"));
        Assert.Throws<GanttException>(() => gantt.SetCalendars([Company, Weekend, Weekend with { Id = "deep", BaseCalendarId = "weekend" }], "company"));
        Assert.Throws<GanttException>(() => gantt.SetCalendars(allOff, "company"));
        Assert.Same(before, gantt.Snapshot);
    }

    [Fact]
    public void RemovingACalendarReturnsItsTasksAndResourcesToTheProjectCalendarInTheSameChange()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, SevenDays], "company");
        gantt.Add(new GanttResource { Id = "r", CalendarId = "seven" });
        gantt.Add(Task("a", Nov(6), Nov(9)) with { CalendarId = "seven" });
        gantt.ClearHistory();
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        gantt.SetCalendars([Company], "company");

        Assert.Null(gantt.Find("a")!.CalendarId);
        Assert.Null(gantt.Snapshot.FindResource("r")!.CalendarId);
        Assert.Equal((Nov(6), Nov(11)), DatesOf(gantt, "a"));
        var change = Assert.Single(changes);
        Assert.True(change.CalendarChanged);
        Assert.Equal(GanttChangeParts.Calendar | GanttChangeParts.Dates, change.GetTaskChanges("a"));
        Assert.Equal(GanttChangeParts.Calendar, change.GetResourceChanges("r"));
        gantt.Undo();
        Assert.Equal(("seven", "seven"), (gantt.Find("a")!.CalendarId, gantt.Snapshot.FindResource("r")!.CalendarId));
        Assert.Equal(F(Nov(9)), gantt.Find("a")!.Finish);
    }

    [Fact]
    public void SkippedChangesToOtherCalendarsKeepTheRemovalOfACalendarUndoable()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, SevenDays], "company");
        gantt.ClearHistory();
        gantt.SetCalendars([Company], "company");
        var changed = Company with { Days = [] };

        gantt.SetCalendars([changed, Late], "late", new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();

        Assert.Equal([changed, SevenDays, Late], gantt.Snapshot.Calendars);
        Assert.Equal("late", gantt.Snapshot.Calendar.Id);
    }

    [Fact]
    public void ASkippedRemovalOfTheProjectCalendarOfAnOlderVersionKeepsItThereWithTheOtherChanges()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company, SevenDays], "seven");
        gantt.ClearHistory();
        gantt.SetCalendars([Company, SevenDays], "company");
        var changed = Company with { Days = [] };

        gantt.SetCalendars([changed, Late], "company", new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();

        Assert.Equal([changed, SevenDays, Late], gantt.Snapshot.Calendars);
        Assert.Equal("seven", gantt.Snapshot.Calendar.Id);
    }

    [Fact]
    public void ASkippedRemovalOfABaseCalendarOfAnOlderVersionKeepsItThereWithTheOtherChanges()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, Company, Weekend], GanttCalendar.Default.Id);
        gantt.ClearHistory();
        gantt.SetCalendars([GanttCalendar.Default, Company], GanttCalendar.Default.Id);

        gantt.SetCalendars([GanttCalendar.Default, Late], GanttCalendar.Default.Id, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();

        Assert.Equal([GanttCalendar.Default, Company, Weekend, Late], gantt.Snapshot.Calendars);
        gantt.Redo();
        Assert.Equal([GanttCalendar.Default, Late], gantt.Snapshot.Calendars);
    }

    [Fact]
    public void ATaskCountsTheTimeItsCalendarSharesWithAnyOfItsResources()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, MonToWed, ThuFri, WeekendOnly, Late], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r1", CalendarId = "monToWed" });
        gantt.Add(new GanttResource { Id = "r2", CalendarId = "thuFri" });
        gantt.Add(new GanttResource { Id = "r3" });
        gantt.Add(new GanttResource { Id = "r4", CalendarId = "late" });
        gantt.Add(Task("a", Nov(2), Nov(9)) with { Assignments = [new("r1")] });
        gantt.Add(Task("b", Nov(2), Nov(9)) with { Assignments = [new("r1"), new("r2")] });
        gantt.Add(Task("c", Nov(2), Nov(9)) with { Assignments = [new("r1"), new("r3")] });
        gantt.Add(Task("d", Nov(2), Nov(9)) with { Assignments = [new("r1")], IgnoreResourceCalendars = true });
        gantt.Add(Task("e", Nov(7), Nov(8)) with { CalendarId = "weekendOnly", Assignments = [new("r1")] });
        gantt.Add(Task("f", Nov(2), Nov(2)) with { Assignments = [new("r4")] });
        var snapshot = gantt.Snapshot;

        Assert.Equal([4, 6, 6, 6, 2, 1], Each(snapshot.GetDuration, "a", "b", "c", "d", "e", "f"));
        Assert.Equal(TimeSpan.FromHours(16), snapshot.GetWorkingTime("e"));
        Assert.Equal(TimeSpan.FromHours(4), snapshot.GetWorkingTime("f"));
    }

    [Fact]
    public void ATaskCountsTheTimeOfAnyOfItsResourcesWhenTheirCalendarsOverlap()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, MonToWed, SevenDays], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r1", CalendarId = "monToWed" });
        gantt.Add(new GanttResource { Id = "r2", CalendarId = "seven" });
        gantt.Add(Task("a", Nov(2), Nov(9)) with { Assignments = [new("r1"), new("r2")] });

        Assert.Equal(6, gantt.Snapshot.GetDuration("a"));
    }

    [Fact]
    public void ShiftingAGroupMovesEachLeafInItsOwnCalendar()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays], GanttCalendar.Default.Id);
        gantt.Add(Task("g", Nov(6), Nov(6)));
        gantt.Add(Task("a", Nov(6), Nov(6), "g") with { CalendarId = "seven" });
        gantt.Add(Task("b", Nov(6), Nov(6), "g"));

        gantt.Shift("g", 1);

        Assert.Equal((S(Nov(7)), F(Nov(7)), S(Nov(9)), F(Nov(9))), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish, gantt.Find("b")!.Start, gantt.Find("b")!.Finish));
    }

    [Fact]
    public void ChangingResourcesTheirCalendarsOrTheListKeepsTheDaysOfAutoTasks()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, MonToWed], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", CalendarId = "monToWed" });
        gantt.Add(Task("a", Nov(2), Nov(6)));
        gantt.Add(Task("m", Nov(2), Nov(6)) with { Mode = GanttTaskMode.Manual });
        gantt.Add(Task("s", Nov(9), Nov(9)));
        gantt.Connect(Link("a", "s"));

        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        gantt.Replace(gantt.Find("m")! with { Assignments = [new("r")] });

        Assert.Equal((F(Nov(10)), F(Nov(6)), S(Nov(11))), (gantt.Find("a")!.Finish, gantt.Find("m")!.Finish, gantt.Find("s")!.Start));
        gantt.Replace(new GanttResource { Id = "r" });
        Assert.Equal(F(Nov(6)), gantt.Find("a")!.Finish);
        gantt.Replace(new GanttResource { Id = "r", CalendarId = "monToWed" });
        Assert.Equal(F(Nov(10)), gantt.Find("a")!.Finish);
        gantt.SetCalendars([GanttCalendar.Default, MonToWed with { WeekDays = Off(DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday) }], GanttCalendar.Default.Id);
        Assert.Equal(F(Nov(9)), gantt.Find("a")!.Finish);
        gantt.DeleteResources(["r"]);
        Assert.Equal((F(Nov(6)), F(Nov(6))), (gantt.Find("a")!.Finish, gantt.Find("m")!.Finish));
    }

    [Fact]
    public void ChangingTheCalendarOfATaskThroughItsResourcesPlacesItAndItsGroupAgain()
    {
        var monday = new GanttCalendar { Id = "monday", WeekDays = Off(DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday) };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, ThuFri, monday], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", CalendarId = "thuFri" });
        gantt.Add(new GanttResource { Id = "q" });
        gantt.Add(new GanttResource { Id = "w", CalendarId = "monday" });
        gantt.Add(Task("p", Nov(2), Nov(6)));
        gantt.Add(Task("s", Nov(9), Nov(9)) with { Mode = GanttTaskMode.AsSoonAsPossible, Assignments = [new("r")] });
        gantt.Connect(Link("p", "s"));
        gantt.Add(Task("g", Nov(2), Nov(3)));
        gantt.Add(Task("m", Nov(2), Nov(3), "g") with { Mode = GanttTaskMode.Manual, Progress = 50 });
        gantt.Add(Task("n", Nov(2), Nov(3), "g"));
        Assert.Equal((S(Nov(12)), 25), (gantt.Find("s")!.Start, gantt.Find("g")!.Progress));

        gantt.Replace(gantt.Find("s")! with { Assignments = [new("q")] });
        Assert.Equal(S(Nov(9)), gantt.Find("s")!.Start);
        gantt.Replace(gantt.Find("s")! with { Assignments = [new("r")] });
        gantt.Replace(new GanttResource { Id = "r" });
        Assert.Equal(S(Nov(9)), gantt.Find("s")!.Start);

        gantt.Replace(gantt.Find("m")! with { Assignments = [new("w")] });
        Assert.Equal(16, gantt.Find("g")!.Progress);
        gantt.Replace(new GanttResource { Id = "w" });
        Assert.Equal(25, gantt.Find("g")!.Progress);
    }

    [Fact]
    public void ChangingTheListLeavesTasksWhoseCalendarsStayTheSame()
    {
        var child = new GanttCalendar { Id = "child", BaseCalendarId = GanttCalendar.Default.Id };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, child, MonToWed], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", CalendarId = "monToWed" });
        gantt.Add(Task("t", Nov(2), Nov(2)) with { CalendarId = "child" });
        gantt.Add(Task("u", Nov(2), Nov(2)) with { CalendarId = "child", Assignments = [new("r")] });
        gantt.SetDates("t", At(Nov(2), 7), F(Nov(2)));
        gantt.SetDates("u", At(Nov(2), 7), F(Nov(2)));
        GanttChangedEventArgs? args = null;
        gantt.Changed += (_, e) => args = e;

        gantt.SetCalendars([GanttCalendar.Default, child, MonToWed, SevenDays], GanttCalendar.Default.Id);

        Assert.Equal((At(Nov(2), 7), At(Nov(2), 7)), (gantt.Find("t")!.Start, gantt.Find("u")!.Start));
        Assert.Empty(args!.UpdatedTasks);
    }

    [Fact]
    public void ChangingOnlyTheNamesAndColorsOfCalendarsLeavesTheirTasks()
    {
        var child = new GanttCalendar { Id = "child", BaseCalendarId = GanttCalendar.Default.Id, Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Holiday" }] };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, child, MonToWed], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", CalendarId = "monToWed" });
        gantt.Add(Task("t", Nov(2), Nov(2)) with { CalendarId = "child" });
        gantt.Add(Task("u", Nov(2), Nov(2)) with { CalendarId = "child", Assignments = [new("r")] });
        gantt.SetDates("t", At(Nov(2), 7), F(Nov(2)));
        gantt.SetDates("u", At(Nov(2), 7), F(Nov(2)));
        var overlap = gantt.Snapshot.WorkAt(gantt.Snapshot.RowOf("u"));
        GanttChangedEventArgs? args = null;
        gantt.Changed += (_, e) => args = e;

        gantt.SetCalendars(
            [
                GanttCalendar.Default with { Name = "Base" },
                child with { Name = "Child", Days = [new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Rest", Color = "#ff0000" }] },
                MonToWed with { Name = "Short week" }
            ],
            GanttCalendar.Default.Id);

        Assert.Equal((At(Nov(2), 7), At(Nov(2), 7)), (gantt.Find("t")!.Start, gantt.Find("u")!.Start));
        Assert.Empty(args!.UpdatedTasks);
        Assert.Same(overlap, gantt.Snapshot.WorkAt(gantt.Snapshot.RowOf("u")));
        Assert.Equal(("Rest", "#ff0000"), (gantt.Snapshot.CalendarIndex.Of("child").FindDay(Nov(3))?.Name, gantt.Snapshot.CalendarIndex.Of("child").FindDay(Nov(3))?.Color));
    }

    [Fact]
    public void LagIsCountedInTheOwnCalendarOfTheSuccessorAndTheStartGoesToItsWorkingTime()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays, MonToWed], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", CalendarId = "monToWed" });
        gantt.Add(Task("a", Nov(2), Nov(6)));
        gantt.Add(Task("b", Nov(2), Nov(2)) with { CalendarId = "seven" });
        gantt.Add(Task("c", Nov(2), Nov(2)) with { CalendarId = "seven", Assignments = [new("r")] });
        gantt.Add(Task("d", Nov(2), Nov(2)));

        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("a", "c", lag: 2));
        gantt.Connect(Link("a", "d", lag: 2));

        Assert.Equal([S(Nov(7)), S(Nov(9)), S(Nov(11))], Each(x => gantt.Find(x)!.Start, "b", "c", "d"));
    }

    [Fact]
    public void GroupsCountInTheProjectCalendarAndCannotTakeACalendar()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays], GanttCalendar.Default.Id);
        gantt.Add(Task("g", Nov(6), Nov(6)) with { CalendarId = "seven" });
        gantt.Add(Task("a", Nov(6), Nov(9), "g") with { CalendarId = "seven" });

        Assert.Equal("seven", gantt.Find("g")!.CalendarId);
        Assert.Equal((4, 2), (gantt.Snapshot.GetDuration("a"), gantt.Snapshot.GetDuration("g")));
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("g")! with { CalendarId = GanttCalendar.Default.Id }));
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("g")! with { IgnoreResourceCalendars = true }));
        gantt.Replace(gantt.Find("g")! with { CalendarId = null });
        Assert.Null(gantt.Find("g")!.CalendarId);
    }

    [Fact]
    public void SlackIsCountedInTheCalendarOfEachTask()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays], GanttCalendar.Default.Id);
        gantt.Add(Task("a", Nov(2), Nov(12)));
        gantt.Add(Task("b", Nov(2), Nov(6)) with { CalendarId = "seven" });
        gantt.Add(Task("c", Nov(2), Nov(6)));
        gantt.Add(Task("x", Nov(2), Nov(6)) with { CalendarId = "seven" });
        gantt.Add(Task("y", Nov(9), Nov(10)));
        gantt.Connect(Link("x", "y"));

        var path = gantt.Snapshot.GetCriticalPath(0, false);

        Assert.Equal([0, 6, 4, 4, 2], Each(path.GetSlack, "a", "b", "c", "x", "y"));
        Assert.Equal((F(Nov(12)), F(Nov(10))), (path.GetLateFinish("b"), path.GetLateFinish("x")));
    }

    [Fact]
    public void CalendarsAndTheirReferencesAreSavedAndRead()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([Company with { Name = "Company" }, Weekend, Late], "company");
        gantt.Add(new GanttResource { Id = "r", Name = "Ann", CalendarId = "late" });
        gantt.Add(Task("a", Nov(6), Nov(9)) with { CalendarId = "weekend", Assignments = [new("r")], IgnoreResourceCalendars = true });
        gantt.Add(Task("g", Nov(6), Nov(6)) with { CalendarId = "late" });
        gantt.Add(Task("b", Nov(6), Nov(6), "g"));
        var json = gantt.ToJson();
        var copy = new Gantt();

        Assert.Empty(copy.LoadJson(json));

        Assert.Equal(json, copy.ToJson());
        Assert.Equal(gantt.Snapshot.Calendars, copy.Snapshot.Calendars);
        Assert.Equal("company", copy.Snapshot.Calendar.Id);
        Assert.Equal(gantt.Snapshot.Tasks, copy.Snapshot.Tasks);
        Assert.Equal(gantt.Snapshot.Resources, copy.Snapshot.Resources);
        Assert.Contains("\"projectCalendar\":\"company\"", json, StringComparison.Ordinal);
        Assert.Contains("\"base\":\"company\"", json, StringComparison.Ordinal);
        Assert.Contains("\"calendar\":\"weekend\",\"ignoreResourceCalendars\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongCalendarsInJsonAreReportedAndFixed()
    {
        var gantt = new Gantt();

        var issues = gantt.LoadJson(
            """
            {"format":"mussel-gantt","version":4,
             "calendars":[{"id":"company"},{"id":"company"},{"id":"night","base":"missing"},{"id":"deep","base":"night2"},{"id":"night2","base":"company"}],
             "projectCalendar":"nowhere",
             "resources":[{"id":"r","calendar":"gone"}],
             "tasks":[{"id":"a","start":"2026-11-02","finish":"2026-11-02","calendar":"lost"}]}
            """);

        Assert.Equal(
            [
                (GanttIssueSeverity.Error, "company", null, null),
                (GanttIssueSeverity.Error, "night", null, null),
                (GanttIssueSeverity.Error, "deep", null, null),
                (GanttIssueSeverity.Warning, "nowhere", null, null),
                (GanttIssueSeverity.Warning, "gone", null, "r"),
                (GanttIssueSeverity.Warning, "lost", "a", null)
            ],
            issues.Select(static x => (x.Severity, x.Arguments[0], x.TaskId, x.ResourceId)));
        Assert.All(issues, static x => Assert.Equal(GanttIssueKind.InvalidCalendar, x.Kind));
        var snapshot = gantt.Snapshot;
        Assert.Equal(["company", "night", "deep", "night2"], snapshot.Calendars.Select(static x => x.Id));
        Assert.Equal("company", snapshot.Calendar.Id);
        Assert.Equal([null, null, "company"], snapshot.Calendars.Skip(1).Select(static x => x.BaseCalendarId));
        Assert.Equal(("lost", "gone"), (snapshot.Find("a")!.CalendarId, snapshot.FindResource("r")!.CalendarId));
    }

    [Fact]
    public void BindingReadsAndWritesTheCalendarsOfTasksAndResources()
    {
        var board = new Board
        {
            Cards = [new Card { Id = 1, Begin = S(Nov(6)), End = F(Nov(9)), Calendar = "seven", Ignore = true }],
            Members = [new Member { Id = 10, Calendar = "seven" }]
        };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays], GanttCalendar.Default.Id);
        gantt.Bind(board, static b => b
            .Tasks(static x => x.Cards, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Calendar(static x => x.Calendar).IgnoreResourceCalendars(static x => x.Ignore))
            .Resources(static x => x.Members, static r => r.Id(static x => x.Id).Calendar(static x => x.Calendar)));

        Assert.Equal(("seven", true, 4), (gantt.Find("1")!.CalendarId, gantt.Find("1")!.IgnoreResourceCalendars, gantt.Snapshot.GetDuration("1")));
        Assert.Equal("seven", gantt.Snapshot.FindResource("10")!.CalendarId);
        gantt.Replace(gantt.Find("1")! with { CalendarId = null, IgnoreResourceCalendars = false });
        gantt.Replace(new GanttResource { Id = "10" });
        Assert.Equal((null, false, F(Nov(11))), (board.Cards[0].Calendar, board.Cards[0].Ignore, board.Cards[0].End));
        Assert.Null(board.Members[0].Calendar);
    }

    [Fact]
    public void ACalendarThatTheItemCannotHoldIsRefused()
    {
        var board = new Board { Cards = [new Card { Id = 1, Begin = S(Nov(2)), End = F(Nov(2)), Shift = 1 }] };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays with { Id = "1" }, SevenDays with { Id = "2" }], GanttCalendar.Default.Id);
        gantt.Bind(board, static b => b.Tasks(static x => x.Cards, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Calendar(static x => x.Shift)));

        Assert.Equal("1", gantt.Find("1")!.CalendarId);
        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("1")! with { CalendarId = GanttCalendar.Default.Id }));
        gantt.Replace(gantt.Find("1")! with { CalendarId = "2" });
        Assert.Equal(2, board.Cards[0].Shift);
    }

    private static GanttWorkingTime Hours(int from, int to) => new(TimeSpan.FromHours(from), TimeSpan.FromHours(to));

    private static IEnumerable<T> Each<T>(Func<string, T> read, params string[] ids) => ids.Select(read);

    private sealed class Board
    {
        public List<Card> Cards { get; set; } = [];

        public List<Member> Members { get; set; } = [];
    }

    private sealed class Card
    {
        public int Id { get; set; }

        public DateTime Begin { get; set; }

        public DateTime End { get; set; }

        public string? Calendar { get; set; }

        public bool Ignore { get; set; }

        public int? Shift { get; set; }
    }

    private sealed class Member
    {
        public int Id { get; set; }

        public string? Calendar { get; set; }
    }
}
