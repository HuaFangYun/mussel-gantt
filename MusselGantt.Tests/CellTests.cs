namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CellTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public CellTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task EachColumnReadsItsOwnText()
    {
        var gantt = Sample();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })]));

        var results = new List<ScriptCommitResult>
        {
            await Commit(view, "c", "Name", "Review\r\nplan"),
            await Commit(view, "c", "Duration", "５"),
            await Commit(view, "c", "Progress", " 30% "),
            await Commit(view, "c", "Predecessors", "3SS"),
            await Commit(view, "c", "Resources", "Kim, kim; Lee"),
            await Commit(view, "c", "Mode", "MANUAL"),
            await Commit(view, "c", "Notes", "First line\nSecond line")
        };

        var c = gantt.Find("c")!;
        Assert.All(results, static x => Assert.True(x.Accepted));
        Assert.Equal(("Reviewplan", Nov(11), Nov(17), 30, GanttTaskMode.Manual, "First line\nSecond line"), (c.Name, DaysOf(gantt, c).Start, DaysOf(gantt, c).Finish, c.Progress, c.Mode, c.Notes));
        Assert.Equal(GanttDependencyType.StartToStart, Assert.Single(gantt.Snapshot.Dependencies, static x => x.SuccessorId == "c").Type);
        Assert.Equal(["Kim", "Lee"], c.Assignments.Select(x => gantt.Snapshot.Resources.Single(r => r.Id == x.ResourceId).Name));

        await Commit(view, "c", "Notes", string.Empty);
        await Commit(view, "c", "Progress", string.Empty);

        Assert.Null(gantt.Find("c")!.Notes);
        Assert.Equal(30, gantt.Find("c")!.Progress);
    }

    [Fact]
    public async Task ATextThatCannotBeReadIsRefusedWithItsReason()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;

        var duration = await Commit(view, "c", "Duration", "abc");
        var progress = await Commit(view, "c", "Progress", "101", duration.Rejections);
        var finish = await Commit(view, "c", "Finish", "11/2", progress.Rejections);
        var missing = await Commit(view, "c", "Predecessors", "9", finish.Rejections);

        Assert.Equal((false, "The value 'abc' can't be read."), (duration.Accepted, duration.Reason));
        Assert.Equal((false, "The value '101' is out of range."), (progress.Accepted, progress.Reason));
        Assert.Equal((false, "The finish date is earlier than the start date."), (finish.Accepted, finish.Reason));
        Assert.False(missing.Accepted);
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    [Fact]
    public async Task ADateWithoutAYearTakesTheYearNearestToTheCellOrTodayOnTheEmptyRow()
    {
        var gantt = Create([Task("a", new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23))]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TimeProvider, new FixedTime(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero))));

        var moved = await Commit(view, "a", "Start", "1/4");
        var added = await Commit(view, null, "Start", "1/6");
        var named = await Commit(view, "a", "Finish", "Fri 1/8/2027");

        Assert.True(moved.Accepted && added.Accepted && named.Accepted);
        Assert.Equal((new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 8)), DatesOf(gantt, "a"));
        Assert.Equal(new DateOnly(2026, 1, 6), DatesOf(gantt, added.Id!).Start);
    }

    [Fact]
    public async Task ZeroMakesAMilestoneAndAMilestoneDateMovesBothEnds()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Commit(view, "c", "Duration", "0");
        await Commit(view, "m", "Finish", "11/16/2026");

        Assert.Equal((GanttTaskKind.Milestone, Nov(11), Nov(11)), (gantt.Find("c")!.Kind, DatesOf(gantt, "c").Start, DatesOf(gantt, "c").Finish));
        Assert.Equal((Nov(16), Nov(16)), DatesOf(gantt, "m"));
    }

    [Fact]
    public async Task WritingADatePushesTheSuccessors()
    {
        var gantt = Sample();
        GanttCellCommittedEventArgs? committed = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CellCommitted, e => committed = e));

        var result = await Commit(view, "a", "Duration", "6");
        var first = committed!;
        var unchanged = await Commit(view, "c", "Name", "Review");

        var cell = Assert.Single(first.Cells);
        Assert.Equal(("Tasks rescheduled: 1", null), (result.Notice, unchanged.Notice));
        Assert.Equal((Nov(10), Nov(10)), (DatesOf(gantt, "b").Start, DatesOf(gantt, "m").Start));
        Assert.Equal(("a", "Duration", "6"), (cell.TaskId, cell.ColumnId, cell.Text));
        Assert.Contains("b", first.Changes.UpdatedTasks);
    }

    [Fact]
    public async Task TheEmptyRowAddsATaskUnderTheParentOfTheLastRow()
    {
        var gantt = Create([Task("g", Nov(2), Nov(2)), Task("a", Nov(4), Nov(6), "g")]);
        var view = RenderView(gantt);

        var result = await Commit(view, null, "Name", "New");

        var task = gantt.Find(result.Id!)!;
        Assert.True(result.Accepted);
        Assert.Equal(("New", "g", Nov(4), Nov(4), GanttTaskMode.Auto), (task.Name, task.ParentId, DaysOf(gantt, task).Start, DaysOf(gantt, task).Finish, task.Mode));
        Assert.Equal(result.Id, gantt.Snapshot.Tasks[^1].Id);
    }

    [Fact]
    public async Task TheEmptyRowFollowsTheLastShownRowPastACollapsedGroup()
    {
        var gantt = Create([Task("x", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("a", Nov(4), Nov(5), "g"), Task("b", Nov(9), Nov(10), "g")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        var result = await Commit(view, null, "Name", "New");

        var task = gantt.Find(result.Id!)!;
        Assert.Null(task.ParentId);
        Assert.Equal(Nov(4), DaysOf(gantt, task).Start);
    }

    [Fact]
    public async Task PastingFillsFromTheCornerAddsRowsBelowAndCountsTheCellsNotRead()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(4, "Name", [["C2", "x"], ["D", "2", "11/9/2026"], ["E", "3"]], Stamp(view), 0, null));
        var undone = gantt.CanUndo;
        gantt.Undo();

        Assert.True(result.Accepted);
        Assert.Equal("Cells that couldn't be read: 1", result.Reason);
        Assert.True(undone);
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.Equal("c", gantt.Find("c")!.Name);
    }

    [Fact]
    public async Task PastedRowsBelowTakeTheirValues()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await view.InvokeAsync(() => view.Instance.PasteCellsAsync(4, "Name", [["C2", "x"], ["D", "2"], ["E", "3"]], Stamp(view), 0, null));

        var added = gantt.Snapshot.Tasks.Skip(5).ToList();
        Assert.Equal("C2", gantt.Find("c")!.Name);
        Assert.Equal(["D", "E"], added.Select(static x => x.Name));
        Assert.Equal([(Nov(11), Nov(12)), (Nov(11), Nov(13))], added.Select(x => DaysOf(gantt, x)));
        Assert.All(added, static x => Assert.Null(x.ParentId));
    }

    [Fact]
    public async Task OneRowWritesTheStartThenTheFinishThenTheDuration()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(4, "Duration", [["2", "11/16/2026", "11/20/2026"]], Stamp(view), 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "c"));
    }

    [Fact]
    public async Task FillDownCopiesTheFirstRowAndFillWritesTheTypedText()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var down = await view.InvokeAsync(() => view.Instance.FillCellsAsync(1, 4, "Name", "Name", null, Stamp(view), 0, null));
        var typed = await view.InvokeAsync(() => view.Instance.FillCellsAsync(1, 2, "Progress", "Progress", "60", Stamp(view), 0, null));

        Assert.True(down.Accepted && typed.Accepted);
        Assert.Equal(["g", "a", "a", "a", "a"], gantt.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal((60, 60), (gantt.Find("a")!.Progress, gantt.Find("b")!.Progress));
    }

    [Fact]
    public async Task DeleteClearsOnlyTheColumnsThatCanBeEmpty()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.ClearCellsAsync(2, 2, "Name", "Progress", Stamp(view), 0, null));

        var b = gantt.Find("b")!;
        Assert.True(result.Accepted);
        Assert.Equal((string.Empty, Nov(9), Nov(9)), (b.Name, DaysOf(gantt, b).Start, DaysOf(gantt, b).Finish));
        Assert.DoesNotContain(gantt.Snapshot.Dependencies, static x => x.SuccessorId == "b");
    }

    [Fact]
    public async Task RangesSentBeforeTheRowsChangedAreRefusedAndWriteNoOtherTask()
    {
        const string changed = "The schedule has changed. Try again.";
        var gantt = Sample();
        var view = RenderView(gantt);
        var stamp = Stamp(view);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var cleared = await view.InvokeAsync(() => view.Instance.ClearCellsAsync(1, 1, "Name", "Name", stamp, 0, null));
        var pasted = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(1, "Name", [["x"], ["y"]], stamp, cleared.Rejections, null));
        var filled = await view.InvokeAsync(() => view.Instance.FillCellsAsync(1, 2, "Name", "Name", "z", stamp, pasted.Rejections, null));

        Assert.Equal((false, changed, false, changed, false, changed), (cleared.Accepted, cleared.Reason, pasted.Accepted, pasted.Reason, filled.Accepted, filled.Reason));
        Assert.Equal(["g", "a", "b", "m", "c"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task ACopySentBeforeTheRowsChangedIsRefusedAndCopiesNoOtherTask()
    {
        var rejected = new List<GanttCommitRejectedEventArgs>();
        var view = RenderView(Sample(), parameters => parameters.Add(static p => p.CommitRejected, rejected.Add));
        var bridge = new GanttScriptBridge(view.Instance);
        var stamp = Stamp(view);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var stale = await view.InvokeAsync(() => bridge.CopyCellsAsync(1, 1, "Name", "Name", stamp));
        var current = await view.InvokeAsync(() => bridge.CopyCellsAsync(1, 1, "Name", "Name", Stamp(view)));

        Assert.Null(stale);
        Assert.Equal("c\r\n", current);
        Assert.Equal([(GanttOperation.Cell, "The schedule has changed. Try again.")], rejected.Select(static x => (x.Operation, x.Reason.Message)));
    }

    [Fact]
    public void CopyGivesTheEditTextsAsTabSeparatedLines()
    {
        var gantt = Create([Task("a", Nov(2), Nov(6)) with { Name = "Plan\tdraft" }, Task("b", Nov(9), Nov(9)) with { Name = "\"Quoted\"" }]);
        var view = RenderView(gantt);

        var names = view.Instance.CopyCells(0, 1, "Name", "Name");
        var dates = view.Instance.CopyCells(1, 0, "Finish", "Start");

        Assert.Equal("\"Plan\tdraft\"\r\n\"\"\"Quoted\"\"\"\r\n", names);
        Assert.Equal("11/2/2026\t11/6/2026\r\n11/9/2026\t11/9/2026\r\n", dates);
    }

    [Fact]
    public async Task CellsThatCannotBeWrittenAreRefusedAloneAndSkippedInARange()
    {
        var gantt = Sample();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "c" ? GanttTaskPermissions.Progress : GanttTaskPermissions.All));

        var group = await Commit(view, "g", "Duration", "3");
        var locked = await Commit(view, "c", "Name", "x", group.Rejections);
        var range = await view.InvokeAsync(() => view.Instance.FillCellsAsync(0, 2, "Progress", "Progress", "70", Stamp(view), locked.Rejections, null));

        Assert.Equal((false, "This task can't be changed."), (group.Accepted, group.Reason));
        Assert.False(locked.Accepted);
        Assert.True(range.Accepted);
        Assert.Equal((70, 70, "c"), (gantt.Find("a")!.Progress, gantt.Find("b")!.Progress, gantt.Find("c")!.Name));
    }

    [Fact]
    public async Task TheBeforeEventSeesTheCellsAndCanRefuse()
    {
        var gantt = Sample();
        IReadOnlyList<GanttCellInput>? cells = null;
        GanttCommitRejectedEventArgs? rejected = null;
        var committed = false;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.CellCommitting, e =>
            {
                cells = e.Cells;
                e.Cancel = true;
                e.Reason = "Locked";
            })
            .Add(static p => p.CellCommitted, _ => committed = true)
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Commit(view, "c", "Duration", "4");

        Assert.Equal((false, "Locked"), (result.Accepted, result.Reason));
        var cell = Assert.Single(cells!);
        Assert.Equal(("c", "Duration", "4"), (cell.TaskId, cell.ColumnId, cell.Text));
        Assert.Equal((GanttOperation.Cell, GanttReasonKind.App), (rejected!.Operation, rejected.Reason.Kind));
        Assert.False(committed);
        Assert.Equal(Nov(13), DatesOf(gantt, "c").Finish);
    }

    [Fact]
    public async Task ACellChangedSinceTheEditBeganIsRefused()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;
        gantt.SetDates("c", S(Nov(12)), F(Nov(13)));

        var dates = await view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Duration", "5", version, 0, null));
        var name = await view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Name", "x", version, dates.Rejections, null));

        Assert.Equal((false, "The schedule has changed. Try again."), (dates.Accepted, dates.Reason));
        Assert.True(name.Accepted);
    }

    [Fact]
    public async Task AReadOnlyViewRefusesTheCells()
    {
        var gantt = Sample();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ReadOnly, true));

        var result = await Commit(view, "c", "Name", "x");

        Assert.False(result.Accepted);
        Assert.Equal("c", gantt.Find("c")!.Name);
    }

    [Fact]
    public void CellsCarryTheirEditTextAndTheReadOnlyMark()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var a = view.Find(".mussel-gantt-table .mussel-gantt-row[data-id='a']");
        var g = view.Find(".mussel-gantt-table .mussel-gantt-row[data-id='g']");

        Assert.Equal("11/2/2026", a.QuerySelector("[data-col='Start']")!.GetAttribute("data-edit"));
        Assert.Equal(Nov(2).DayNumber.ToString(CultureInfo.InvariantCulture), a.QuerySelector("[data-col='Start']")!.GetAttribute("data-day"));
        Assert.Equal("40", a.QuerySelector("[data-col='Progress']")!.GetAttribute("data-edit"));
        Assert.True(a.QuerySelector("[data-col='Number']")!.HasAttribute("aria-readonly"));
        Assert.False(a.QuerySelector("[data-col='Duration']")!.HasAttribute("aria-readonly"));
        Assert.True(g.QuerySelector("[data-col='Duration']")!.HasAttribute("aria-readonly"));
        Assert.False(g.QuerySelector("[data-col='Name']")!.HasAttribute("aria-readonly"));
    }

    [Fact]
    public void RowsAndCellsCarryTheTreegridAttributes()
    {
        var gantt = Create([Task("x", Nov(2), Nov(6)), Task("y", Nov(3), Nov(4)) with { Mode = GanttTaskMode.Manual }, Task("g", Nov(2), Nov(2)), Task("g1", Nov(9), Nov(10), "g"), Task("g2", Nov(9), Nov(10), "g")], [Link("x", "y")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })]));

        var rows = view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").ToDictionary(static x => x.GetAttribute("data-id")!);
        var y = rows["y"];

        Assert.Equal(("1", "3", "2"), (y.GetAttribute("aria-level"), y.GetAttribute("aria-setsize"), y.GetAttribute("aria-posinset")));
        Assert.Equal(("2", "2", "2", "true"), (rows["g2"].GetAttribute("aria-level"), rows["g2"].GetAttribute("aria-setsize"), rows["g2"].GetAttribute("aria-posinset"), rows["g"].GetAttribute("aria-expanded")));
        Assert.Equal([.. Enumerable.Range(1, GanttColumn.Defaults.Length).Select(static x => x.ToString(CultureInfo.InvariantCulture))], y.QuerySelectorAll(".mussel-gantt-cell").Select(static x => x.GetAttribute("aria-colindex")));
        Assert.Equal("true", y.QuerySelector("[data-col='Start']")!.GetAttribute("aria-invalid"));
        Assert.False(y.QuerySelector("[data-col='Finish']")!.HasAttribute("aria-invalid"));
        Assert.Equal(GanttTexts.English.Modes[GanttTaskMode.Manual], y.QuerySelector("[data-col='Mode']")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task AnUnchangedDateKeepsItsTimeInTheDayPrecision()
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 8), Finish = At(Nov(2), 12) });
            gantt.Add(new GanttTask { Id = "b", Name = "b", Start = At(Nov(2), 13), Finish = At(Nov(3), 12), Deadline = At(Nov(4), 12), Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(2), 13)) });
        }

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })]));
        string Text(string id, string column) => view.Find($".mussel-gantt-table .mussel-gantt-row[data-id='{id}'] [data-col='{column}']").GetAttribute("data-edit")!;
        var start = Text("b", "Start");
        var finish = Text("a", "Finish");
        var deadline = Text("b", "Deadline");
        var constraint = Text("b", "ConstraintDate");

        var results = new[]
        {
            await Commit(view, "b", "Start", start),
            await Commit(view, "a", "Finish", finish),
            await Commit(view, "b", "Deadline", deadline),
            await Commit(view, "b", "ConstraintDate", constraint)
        };

        Assert.All(results, static x => Assert.True(x.Accepted));
        Assert.Equal((At(Nov(2), 12), At(Nov(2), 13), At(Nov(3), 12), At(Nov(4), 12), At(Nov(2), 13)), (gantt.Find("a")!.Finish, gantt.Find("b")!.Start, gantt.Find("b")!.Finish, gantt.Find("b")!.Deadline, gantt.Find("b")!.Constraint!.Value.Date));
        await Commit(view, "b", "Start", "11/3/2026");
        Assert.Equal(S(Nov(3)), gantt.Find("b")!.Start);
    }

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string? id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
