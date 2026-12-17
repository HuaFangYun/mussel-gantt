namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class ResourceTests
{
    private static readonly GanttCalendar MonToWed = new() { Id = "monToWed", WeekDays = Off(DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday) };

    private static readonly GanttCalendar SevenDays = new() { Id = "seven", WeekDays = [] };

    [Fact]
    public void UnitsMaxUnitsAndParentsAreChecked()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "team" });
        gantt.Add(new GanttResource { Id = "p", ParentId = "team" });
        gantt.Add(Task("a", Nov(2), Nov(2)));
        var before = gantt.Snapshot;

        Assert.Throws<GanttException>(() => gantt.Replace(gantt.Find("a")! with { Assignments = [new("p", -1)] }));
        Assert.Throws<GanttException>(() => gantt.Add(new GanttResource { Id = "q", MaxUnits = -1 }));
        Assert.Throws<GanttException>(() => gantt.Add(new GanttResource { Id = "q", ParentId = "missing" }));
        Assert.Throws<GanttException>(() => gantt.Add(new GanttResource { Id = "q", ParentId = "q" }));
        Assert.Throws<GanttException>(() => gantt.Replace(new GanttResource { Id = "team", ParentId = "p" }));
        Assert.Same(before, gantt.Snapshot);

        gantt.Replace(gantt.Find("a")! with { Assignments = [new("p", 0), new("team", 250)] });

        Assert.Equal([new GanttAssignment("p", 0), new GanttAssignment("team", 250)], gantt.Find("a")!.Assignments);
        Assert.Equal(["p"], gantt.Snapshot.GetChildResources("team").Select(static x => x.Id));
        Assert.Empty(gantt.Snapshot.GetChildResources("p"));
    }

    [Fact]
    public void UnitsMaxUnitsAndParentsAreChangesThatUndo()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "team" });
        gantt.Add(new GanttResource { Id = "p" });
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("p")] });
        gantt.ClearHistory();
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        gantt.Replace(gantt.Find("a")! with { Assignments = [new("p", 50)] });
        gantt.Replace(new GanttResource { Id = "p", MaxUnits = 50, ParentId = "team" });

        Assert.Equal(GanttChangeParts.Assignments, changes[0].GetTaskChanges("a"));
        Assert.Equal(GanttChangeParts.Units | GanttChangeParts.Parent, changes[1].GetResourceChanges("p"));
        gantt.Undo();
        gantt.Undo();
        Assert.Equal((100, null, 100), (gantt.Snapshot.FindResource("p")!.MaxUnits, gantt.Snapshot.FindResource("p")!.ParentId, gantt.Find("a")!.Assignments[0].Units));
    }

    [Fact]
    public void DeletingAParentResourceMovesItsChildrenUp()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "org" });
        gantt.Add(new GanttResource { Id = "team", ParentId = "org" });
        gantt.Add(new GanttResource { Id = "p1", ParentId = "team" });
        gantt.Add(new GanttResource { Id = "p2", ParentId = "team" });
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("team"), new("p1", 50)] });
        gantt.ClearHistory();

        gantt.DeleteResources(["team"]);

        Assert.Equal(["org", "org"], ParentsOf(gantt, "p1", "p2"));
        Assert.Equal([new GanttAssignment("p1", 50)], gantt.Find("a")!.Assignments);
        gantt.Undo();
        Assert.Equal(["team", "team"], ParentsOf(gantt, "p1", "p2"));
        Assert.Equal(2, gantt.Find("a")!.Assignments.Length);
    }

    [Fact]
    public void RenamingAResourceRenamesTheParentsOfItsChildren()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "team" });
        gantt.Add(new GanttResource { Id = "p", ParentId = "team" });
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("team", 30)] });

        gantt.RenameResource("team", "crew");

        Assert.Equal("crew", gantt.Snapshot.FindResource("p")!.ParentId);
        Assert.Equal([new GanttAssignment("crew", 30)], gantt.Find("a")!.Assignments);
    }

    [Fact]
    public void TheLoadOfAResourceIsJudgedDayByDay()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r" });
        gantt.Add(Task("a", Nov(2), Nov(3)) with { Assignments = [new("r", 50)] });
        gantt.Add(Task("b", Nov(3), Nov(4)) with { Assignments = [new("r")] });
        var snapshot = gantt.Snapshot;

        Assert.Equal(Load(4, 8, false), snapshot.GetResourceLoad("r", At(Nov(2), 0), At(Nov(3), 0)));
        Assert.Equal(Load(12, 8, true), snapshot.GetResourceLoad("r", At(Nov(3), 0), At(Nov(4), 0)));
        Assert.Equal(Load(24, 24, true), snapshot.GetResourceLoad("r", At(Nov(2), 0), At(Nov(5), 0)));
        Assert.Equal(Load(1.5, 1, true), snapshot.GetResourceLoad("r", At(Nov(3), 9), At(Nov(3), 10)));
        Assert.Equal(Load(0, 0, false), snapshot.GetResourceLoad("r", At(Nov(3), 12), At(Nov(3), 13)));
        Assert.Equal(default, snapshot.GetResourceLoad("missing", At(Nov(2), 0), At(Nov(3), 0)));
        Assert.Equal(default, snapshot.GetResourceLoad("r", At(Nov(3), 0), At(Nov(2), 0)));
    }

    [Fact]
    public void TheLoadUsesMaxUnitsAndCalendarsAndLeavesOutGroupsAndMilestones()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, MonToWed], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "r", MaxUnits = 200, CalendarId = "monToWed" });
        gantt.Add(Task("g", Nov(2), Nov(2)) with { Assignments = [new("r")] });
        gantt.Add(Task("c", Nov(2), Nov(2), "g") with { Assignments = [new("r", 150)] });
        gantt.Add(Milestone("m", Nov(2)) with { Assignments = [new("r")] });
        gantt.Add(Task("t", Nov(5), Nov(5)) with { Assignments = [new("r")], IgnoreResourceCalendars = true });
        var snapshot = gantt.Snapshot;

        Assert.Equal(Load(12, 16, false), snapshot.GetResourceLoad("r", At(Nov(2), 0), At(Nov(3), 0)));
        Assert.Equal(Load(8, 0, true), snapshot.GetResourceLoad("r", At(Nov(5), 0), At(Nov(6), 0)));
    }

    [Fact]
    public void ATeamAddsUpItsMembersAndIsOverWhenAnyMemberIs()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "team", MaxUnits = 500 });
        gantt.Add(new GanttResource { Id = "p1", ParentId = "team" });
        gantt.Add(new GanttResource { Id = "p2", ParentId = "team", MaxUnits = 50 });
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("team")] });
        gantt.Add(Task("b", Nov(2), Nov(2)) with { Assignments = [new("p1")] });
        gantt.Add(Task("c", Nov(3), Nov(3)) with { Assignments = [new("p2")] });
        var snapshot = gantt.Snapshot;

        Assert.Equal(Load(16, 12, true), snapshot.GetResourceLoad("team", At(Nov(2), 0), At(Nov(3), 0)));
        Assert.Equal(Load(8, 8, false), snapshot.GetResourceLoad("p1", At(Nov(2), 0), At(Nov(3), 0)));
        Assert.Equal(Load(8, 12, true), snapshot.GetResourceLoad("team", At(Nov(3), 0), At(Nov(4), 0)));
        Assert.Equal(Load(0, 12, false), snapshot.GetResourceLoad("team", At(Nov(4), 0), At(Nov(5), 0)));
        Assert.Equal(["p1", "p2"], snapshot.GetChildResources("team").Select(static x => x.Id));
    }

    [Fact]
    public void ADeepChainOfResourcesIsAddedUpWithoutRunningOutOfStack()
    {
        const int depth = 100_000;
        var task = Task("t", Nov(2), Nov(2)) with { Assignments = [new($"r{depth - 1}")] };
        var snapshot = new GanttSnapshot(1, [task], [], [.. Enumerable.Range(0, depth).Select(static i => new GanttResource { Id = $"r{i}", ParentId = i == 0 ? null : $"r{i - 1}" })], Internal.CalendarIndex.Default, null);

        Assert.Equal(Load(8, 8, false), snapshot.GetResourceLoad("r0", At(Nov(2), 0), At(Nov(3), 0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALongChainOfParentsIsReadInEitherOrder(bool childFirst)
    {
        const int depth = 20_000;
        var items = Enumerable.Range(0, depth).Select(static i => i == 0 ? "{\"id\":\"r0\"}" : "{\"id\":\"r" + i + "\",\"parent\":\"r" + (i - 1) + "\"}");
        var gantt = new Gantt();

        var issues = gantt.LoadJson("{\"format\":\"mussel-gantt\",\"version\":4,\"resources\":[" + String.Join(',', childFirst ? items.Reverse() : items) + "]}");

        Assert.Empty(issues);
        Assert.Equal(["r0", $"r{depth - 2}"], ParentsOf(gantt, "r1", $"r{depth - 1}"));
    }

    [Fact]
    public void ALongChainOfBoundParentsIsRead()
    {
        const int depth = 20_000;
        var crew = new Crew { Workers = [.. Enumerable.Range(0, depth).Select(static i => new Worker { Id = i + 1, Lead = i == 0 ? null : i, Max = 100 })] };
        var gantt = new Gantt();

        gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max).Parent(static x => x.Lead)));

        Assert.Equal(["1", $"{depth - 1}"], ParentsOf(gantt, "2", $"{depth}"));
    }

    [Fact]
    public async Task TheParentsOfALongChainAreCheckedInOnePass()
    {
        const int depth = 200_000;
        var snapshot = new GanttSnapshot(1, [], [], [.. Enumerable.Range(0, depth).Select(static i => new GanttResource { Id = $"r{i}" })], Internal.CalendarIndex.Default, null);
        var editor = new Internal.SnapshotEditor(snapshot, null);
        GanttResource[] chain = [.. Enumerable.Range(1, depth - 1).Reverse().Select(static i => new GanttResource { Id = $"r{i}", ParentId = $"r{i - 1}" })];

        await System.Threading.Tasks.Task.Run(() => editor.ReplaceResources(chain), Xunit.TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal("r0", editor.FindResource("r1")!.ParentId);
        Assert.Throws<GanttException>(() => editor.ReplaceResources([new GanttResource { Id = "r0", ParentId = $"r{depth - 1}" }]));
    }

    [Fact]
    public void ParentsSwappedByAnIntakeStaySwappedWhenAnEarlierChangeIsUndone()
    {
        var crew = new Crew { Workers = [new Worker { Id = 1, Max = 100 }, new Worker { Id = 2, Lead = 1, Max = 100 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max).Parent(static x => x.Lead)));
        gantt.Add(Task("t", Nov(2), Nov(2)));
        crew.Workers[0].Lead = 2;
        crew.Workers[1].Lead = null;

        binding.Refresh();
        gantt.Undo();

        Assert.Null(gantt.Find("t"));
        Assert.Equal(["2", null], ParentsOf(gantt, "1", "2"));
    }

    [Fact]
    public void UnitsMaxUnitsAndParentsAreSavedAndRead()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "team", MaxUnits = 300 });
        gantt.Add(new GanttResource { Id = "p", ParentId = "team", MaxUnits = 50 }, "team");
        gantt.Add(Task("a", Nov(2), Nov(2)) with { Assignments = [new("p", 50), new("team")] });
        var json = gantt.ToJson();
        var copy = new Gantt();

        Assert.Empty(copy.LoadJson(json));

        Assert.Equal(json, copy.ToJson());
        Assert.Equal(gantt.Snapshot.Resources, copy.Snapshot.Resources);
        Assert.Equal(gantt.Snapshot.Tasks, copy.Snapshot.Tasks);
        Assert.Contains("\"assignments\":[{\"resource\":\"p\",\"units\":50},{\"resource\":\"team\"}]", json, StringComparison.Ordinal);
        Assert.Contains("{\"id\":\"p\",\"maxUnits\":50,\"parent\":\"team\"},{\"id\":\"team\",\"maxUnits\":300}", json, StringComparison.Ordinal);
    }

    [Fact]
    public void FullMaxUnitsAreLeftOutOfTheJson()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r" });

        Assert.Contains("\"resources\":[{\"id\":\"r\"}]", gantt.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void OldResourceListsAreReadAndWrongUnitsAndParentsAreFixed()
    {
        var gantt = new Gantt();

        var issues = gantt.LoadJson(
            """
            {"format":"mussel-gantt","version":3,
             "resources":[{"id":"a","parent":"b"},{"id":"b","parent":"a"},{"id":"c","parent":"missing","maxUnits":-5},{"id":"d","parent":"d","maxUnits":1.5}],
             "tasks":[{"id":"t","start":"2026-11-02","finish":"2026-11-02","resources":["a","b"]},
                      {"id":"u","start":"2026-11-02","finish":"2026-11-02","assignments":[{"resource":"a","units":50},{"resource":"c","units":-1},{"resource":"x"},{"resource":"a"},null,{"units":20}]}]}
            """);

        Assert.Equal(
            [
                (GanttIssueKind.InvalidUnits, null, "c", "c"),
                (GanttIssueKind.InvalidUnits, null, "d", "d"),
                (GanttIssueKind.InvalidResourceParent, null, "b", "b,a"),
                (GanttIssueKind.InvalidResourceParent, null, "c", "c,missing"),
                (GanttIssueKind.InvalidResourceParent, null, "d", "d,d"),
                (GanttIssueKind.InvalidUnits, "u", "c", "c"),
                (GanttIssueKind.InvalidAssignment, "u", null, "u,x"),
                (GanttIssueKind.InvalidAssignment, "u", null, "u,a")
            ],
            issues.Select(static x => (x.Kind, x.TaskId, x.ResourceId, String.Join(',', x.Arguments))));
        var snapshot = gantt.Snapshot;
        Assert.Equal(["b", null, null, null], snapshot.Resources.Select(static x => x.ParentId));
        Assert.Equal([100, 100, 100, 100], snapshot.Resources.Select(static x => x.MaxUnits));
        Assert.Equal([new GanttAssignment("a"), new GanttAssignment("b")], gantt.Find("t")!.Assignments);
        Assert.Equal([new GanttAssignment("a", 50), new GanttAssignment("c")], gantt.Find("u")!.Assignments);
    }

    [Fact]
    public void TheLastParentOfACycleInTheListIsRefused()
    {
        var gantt = new Gantt();

        var issues = gantt.LoadJson(
            """
            {"format":"mussel-gantt","version":4,
             "resources":[{"id":"x","parent":"y"},{"id":"z","parent":"x"},{"id":"y","parent":"z"},{"id":"t","parent":"x"}]}
            """);

        Assert.Equal([(GanttIssueKind.InvalidResourceParent, "y", "y,z")], issues.Select(static x => (x.Kind, x.ResourceId, String.Join(',', x.Arguments))));
        Assert.Equal(["y", "x", null, "x"], ParentsOf(gantt, "x", "z", "y", "t"));
    }

    [Fact]
    public void BindingReadsAndWritesUnitsMaxUnitsAndParents()
    {
        var crew = new Crew
        {
            Jobs = [new Job { Id = 1, Begin = S(Nov(2)), End = F(Nov(2)) }],
            Workers = [new Worker { Id = 2, Lead = 1, Max = 50 }, new Worker { Id = 1, Max = 100 }],
            Duties = [new Duty { JobId = 1, WorkerId = 2, Percent = 50 }]
        };
        var gantt = new Gantt();
        gantt.Bind(crew, static b => b
            .Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End))
            .Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max).Parent(static x => x.Lead))
            .Assignments(static x => x.Duties, static a => a.Task(static x => x.JobId).Resource(static x => x.WorkerId).Units(static x => x.Percent)));

        Assert.Equal(("1", 50), (gantt.Snapshot.FindResource("2")!.ParentId, gantt.Snapshot.FindResource("2")!.MaxUnits));
        Assert.Equal([new GanttAssignment("2", 50)], gantt.Find("1")!.Assignments);
        gantt.Replace(gantt.Find("1")! with { Assignments = [new("2", 75), new("1")] });
        gantt.Replace(new GanttResource { Id = "2", MaxUnits = 80 });
        Assert.Equal([(1, 2, 75), (1, 1, 100)], crew.Duties.Select(static x => (x.JobId, x.WorkerId, x.Percent)));
        Assert.Equal((80, null), (crew.Workers[0].Max, crew.Workers[0].Lead));
    }

    [Fact]
    public void RenamingABoundResourceWritesTheParentOfItsChildren()
    {
        var crew = new Crew { Workers = [new Worker { Id = 2, Lead = 1, Max = 100 }, new Worker { Id = 1, Max = 100 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max).Parent(static x => x.Lead)));

        gantt.RenameResource("1", "3");
        binding.Refresh();

        Assert.Equal((3, 3), (crew.Workers[1].Id, crew.Workers[0].Lead));
        Assert.Equal("3", gantt.Snapshot.FindResource("2")!.ParentId);
    }

    [Fact]
    public void RefreshTakesTheValuesOfAnotherItemWithTheSameId()
    {
        var crew = new Crew { Workers = [new Worker { Id = 1, Max = 100 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max)));
        gantt.Replace(new GanttResource { Id = "1", MaxUnits = 300 });
        crew.Workers.Clear();
        crew.Workers.Add(new Worker { Id = 1, Max = 100 });

        binding.Refresh();

        Assert.Equal(100, gantt.Snapshot.FindResource("1")!.MaxUnits);
    }

    [Fact]
    public void AnItemReplacedByAnotherWithTheSameIdTellsItsUnits()
    {
        var crew = new Crew { Workers = [new Worker { Id = 1, Max = 100 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);
        crew.Workers[0] = new Worker { Id = 1, Max = 50 };

        binding.Refresh();

        Assert.Equal(GanttChangeParts.Units, Assert.Single(events).GetResourceChanges("1") & GanttChangeParts.Units);
    }

    [Fact]
    public void RefreshSwapsTheParentsOfTwoResources()
    {
        var crew = new Crew { Workers = [new Worker { Id = 2, Max = 100 }, new Worker { Id = 1, Lead = 2, Max = 100 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(crew, static b => b.Resources(static x => x.Workers, static r => r.Id(static x => x.Id).MaxUnits(static x => x.Max).Parent(static x => x.Lead)));
        crew.Workers[0].Lead = 1;
        crew.Workers[1].Lead = null;

        binding.Refresh();

        Assert.Equal(["1", null], ParentsOf(gantt, "2", "1"));
    }

    [Fact]
    public void ARenameThatTheParentOfAResourceCannotHoldIsRefused()
    {
        var team = new Team { Members = [new Member { Id = "1" }] };
        var gantt = new Gantt();
        gantt.Bind(team, static b => b.Resources(static x => x.Members, static r => r.Id(static x => x.Id).Parent(static x => x.Lead)));

        Assert.Throws<GanttException>(() => gantt.RenameResource("1", "x"));
        Assert.Equal("1", team.Members[0].Id);
    }

    [Fact]
    public void SkippedChangesToCalendarsUnitsAndParentsStayThroughUndo()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, SevenDays], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "team" });
        gantt.Add(new GanttResource { Id = "r" });
        gantt.Add(Task("a", Nov(2), Nov(2)));
        gantt.ClearHistory();
        var skip = new GanttWriteOptions { History = GanttHistoryMode.Skip };
        gantt.SetProgress("a", 20);

        gantt.Replace(gantt.Find("a")! with { CalendarId = "seven", IgnoreResourceCalendars = true }, skip);
        gantt.Replace(new GanttResource { Id = "r", MaxUnits = 50, CalendarId = "seven", ParentId = "team" }, skip);
        gantt.Undo();

        Assert.Equal((0, "seven", true), (gantt.Find("a")!.Progress, gantt.Find("a")!.CalendarId, gantt.Find("a")!.IgnoreResourceCalendars));
        Assert.Equal(new GanttResource { Id = "r", MaxUnits = 50, CalendarId = "seven", ParentId = "team" }, gantt.Snapshot.FindResource("r"));
    }

    private static IEnumerable<string?> ParentsOf(Gantt gantt, params string[] ids) => ids.Select(x => gantt.Snapshot.FindResource(x)!.ParentId);

    private static GanttResourceLoad Load(double work, double capacity, bool overallocated) =>
        new(TimeSpan.FromHours(work), TimeSpan.FromHours(capacity), overallocated);

    private sealed class Crew
    {
        public List<Job> Jobs { get; set; } = [];

        public List<Worker> Workers { get; set; } = [];

        public List<Duty> Duties { get; set; } = [];
    }

    private sealed class Job
    {
        public int Id { get; set; }

        public DateTime Begin { get; set; }

        public DateTime End { get; set; }
    }

    private sealed class Worker
    {
        public int Id { get; set; }

        public int Max { get; set; }

        public int? Lead { get; set; }
    }

    private sealed class Duty
    {
        public int JobId { get; set; }

        public int WorkerId { get; set; }

        public int Percent { get; set; }
    }

    private sealed class Team
    {
        public List<Member> Members { get; set; } = [];
    }

    private sealed class Member
    {
        public string Id { get; set; } = String.Empty;

        public int? Lead { get; set; }
    }
}
