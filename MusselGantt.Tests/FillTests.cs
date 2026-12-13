namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class FillTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public FillTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TwoRowsContinueTheirNumbersAndTheToggleCopiesThem()
    {
        var gantt = Steps();
        var view = RenderView(gantt);

        var names = await Fill(view, 0, 1, "Name", 3);
        var progress = await Fill(view, 0, 1, "Progress", 3);

        Assert.True(names.Accepted && progress.Accepted);
        Assert.Equal(["Step 1", "Step 2", "Step 3", "Step 4"], gantt.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal([10, 20, 30, 40], gantt.Snapshot.Tasks.Select(static x => x.Progress));
        await Fill(view, 0, 1, "Name", 3, true);
        Assert.Equal(["Step 1", "Step 2", "Step 1", "Step 2"], gantt.Snapshot.Tasks.Select(static x => x.Name));
        Assert.True(gantt.CanUndo);
        gantt.Undo();
        Assert.Equal(["Step 1", "Step 2", "Step 3", "Step 4"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task OneNumberIsCopiedUnlessToggledAndNumbersOutOfRangeAreSkipped()
    {
        var gantt = Steps();
        var view = RenderView(gantt);

        await Fill(view, 0, 0, "Duration", 2);
        await Fill(view, 0, 0, "Progress", 3);
        Assert.Equal([2, 2, 2, 1], gantt.Snapshot.Tasks.Select(x => gantt.Snapshot.GetDuration(x.Id)));
        Assert.Equal([10, 10, 10, 10], gantt.Snapshot.Tasks.Select(static x => x.Progress));
        gantt.SetProgress("a", 98);
        var plus = await Fill(view, 0, 0, "Progress", 3, true);
        await Fill(view, 0, 0, "Duration", 2, true);
        Assert.Equal([98, 99, 100, 10], gantt.Snapshot.Tasks.Select(static x => x.Progress));
        Assert.Null(plus.Reason);
        Assert.Equal([2, 3, 4, 1], gantt.Snapshot.Tasks.Select(x => gantt.Snapshot.GetDuration(x.Id)));
    }

    [Fact]
    public async Task SeveralNumbersFollowTheirLineAndStopAtTheEndOfTheirRange()
    {
        var uneven = Create([Task("a", Nov(2), Nov(2)) with { Progress = 10 }, Task("b", Nov(2), Nov(2)) with { Progress = 20 }, Task("c", Nov(2), Nov(2)) with { Progress = 40 }, Task("d", Nov(2), Nov(2)), Task("e", Nov(2), Nov(2))]);
        var falling = Create([Task("a", Nov(2), Nov(2)) with { Progress = 30 }, Task("b", Nov(2), Nov(2)) with { Progress = 20 }, Task("c", Nov(2), Nov(2)), Task("d", Nov(2), Nov(2)) with { Progress = 50 }, Task("e", Nov(2), Nov(2)) with { Progress = 5 }]);

        await Fill(RenderView(uneven), 0, 2, "Progress", 4);
        var result = await Fill(RenderView(falling), 0, 1, "Progress", 4);

        Assert.Equal([10, 20, 40, 53, 68], uneven.Snapshot.Tasks.Select(static x => x.Progress));
        Assert.Equal([30, 20, 10, 0, 5], falling.Snapshot.Tasks.Select(static x => x.Progress));
        Assert.Null(result.Reason);
    }

    [Fact]
    public async Task TextsCycleWhenTheirWordsDifferAndKeepTheirZerosAndSuffixes()
    {
        var prefixes = Named("A1", "B5", "x", "x");
        var suffixes = Named("1a", "2b", "x", "x");
        var padded = Named("Step 01", "Step 02", "x", "x");
        var above = Named("x", "x", "A1", "B5");
        var below = Named("x", "x", "Step 1", "Step 2");
        var wide = Named("N1234567890123456789", "x");

        await Fill(RenderView(prefixes), 0, 1, "Name", 3);
        await Fill(RenderView(suffixes), 0, 1, "Name", 3);
        await Fill(RenderView(padded), 0, 1, "Name", 3);
        await Fill(RenderView(above), 2, 3, "Name", 0);
        await Fill(RenderView(below), 2, 3, "Name", 0);
        await Fill(RenderView(wide), 0, 0, "Name", 1);

        Assert.Equal(["A1", "B5", "A2", "B6"], prefixes.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal(["1a", "2b", "2a", "3b"], suffixes.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal(["Step 01", "Step 02", "Step 03", "Step 04"], padded.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal(["A0", "B4", "A1", "B5"], above.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal(["Step 1", "Step 0", "Step 1", "Step 2"], below.Snapshot.Tasks.Select(static x => x.Name));
        Assert.Equal(["N1234567890123456789", "N1234567890123456789"], wide.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task DatesMoveByWorkingDaysAndByMonthsOnTheSameDay()
    {
        var single = Create([Task("a", Nov(5), Nov(5)), Task("b", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2)), Task("d", Nov(2), Nov(2))]);
        var spaced = Create([Task("a", Nov(2), Nov(2)), Task("b", Nov(4), Nov(4)), Task("c", Nov(2), Nov(2)), Task("d", Nov(2), Nov(2))]);
        var uneven = Create([Task("a", Nov(2), Nov(2)), Task("b", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1)), Task("c", Nov(2), Nov(2))]);
        var skipped = Create([Task("a", Nov(2), Nov(2)), Task("b", new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 2)), Task("c", new DateOnly(2027, 2, 2), new DateOnly(2027, 2, 2)), Task("d", Nov(2), Nov(2))]);
        var monthly = Create([Task("a", Nov(2), Nov(2)) with { Deadline = F(new DateOnly(2026, 12, 31)) }, Task("b", Nov(2), Nov(2)) with { Deadline = F(new DateOnly(2027, 1, 31)) }, Task("c", Nov(2), Nov(2)), Task("d", Nov(2), Nov(2))]);
        var copied = Create([Task("a", Nov(4), Nov(5)), Task("b", Nov(2), Nov(2))]);
        var finished = Create([Task("a", Nov(4), Nov(5)), Task("b", Nov(2), Nov(2))]);

        await Fill(RenderView(single), 0, 0, "Start", 3);
        await Fill(RenderView(spaced), 0, 1, "Start", 3);
        await Fill(RenderView(uneven), 0, 1, "Start", 2);
        await Fill(RenderView(skipped), 0, 2, "Start", 3);
        await Fill(RenderView(monthly, AllColumns), 0, 1, "Deadline", 3);
        await Fill(RenderView(copied), 0, 0, "Finish", 1, true);
        await Fill(RenderView(finished), 0, 0, "Finish", 1);

        Assert.Equal([Nov(5), Nov(6), Nov(9), Nov(10)], single.Snapshot.Tasks.Select(x => DaysOf(single, x).Start));
        Assert.Equal([Nov(2), Nov(4), Nov(6), Nov(10)], spaced.Snapshot.Tasks.Select(x => DaysOf(spaced, x).Start));
        Assert.Equal(new DateOnly(2026, 12, 30), DatesOf(uneven, "c").Start);
        Assert.Equal(new DateOnly(2027, 3, 15), DatesOf(skipped, "d").Start);
        Assert.Equal([F(new DateOnly(2027, 2, 28)), F(new DateOnly(2027, 3, 31))], monthly.Snapshot.Tasks.Skip(2).Select(static x => x.Deadline!.Value));
        Assert.Equal(Nov(5), DatesOf(copied, "b").Finish);
        Assert.Equal(Nov(6), DatesOf(finished, "b").Finish);
    }

    [Fact]
    public async Task HiddenColumnsTheAppShowsAreFilledToo()
    {
        var gantt = Create([Task("a", Nov(2), Nov(2)) with { Notes = "Note 1" }, Task("b", Nov(2), Nov(2)) with { Notes = "Note 2" }, Task("c", Nov(2), Nov(2))]);

        await Fill(RenderView(gantt, AllColumns), 0, 1, "Notes", 2);

        Assert.Equal("Note 3", gantt.Find("c")!.Notes);
    }

    [Fact]
    public async Task PredecessorsFollowTheRowsKeepTheirTypeAndSkipRowsThatCannotBePointedTo()
    {
        var flat = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(9), Nov(9)), Task("d", Nov(10), Nov(10))], [Link("a", "b", GanttDependencyType.StartToStart)]);
        var nested = Sample();

        await Fill(RenderView(flat), 1, 1, "Predecessors", 3);
        var up = await Fill(RenderView(flat), 1, 1, "Predecessors", 0);
        var parent = await Fill(RenderView(nested), 2, 2, "Predecessors", 1);
        await Fill(RenderView(nested), 2, 2, "Predecessors", 4);

        Assert.Equal(GanttDependencyType.StartToStart, flat.Snapshot.FindDependency("b", "c")!.Type);
        Assert.Equal(GanttDependencyType.StartToStart, flat.Snapshot.FindDependency("c", "d")!.Type);
        Assert.True(up.Accepted);
        Assert.Equal((true, null), (parent.Accepted, parent.Reason));
        Assert.Empty(flat.Snapshot.GetPredecessors("a"));
        Assert.Empty(nested.Snapshot.GetPredecessors("a"));
        Assert.NotNull(nested.Snapshot.FindDependency("m", "c"));
    }

    [Fact]
    public async Task TheToggleCopiesPredecessorsAndAnEmptySourceClearsThem()
    {
        var copied = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)), Task("c", Nov(9), Nov(9)), Task("d", Nov(10), Nov(10))], [Link("a", "b", GanttDependencyType.StartToStart)]);
        var cleared = Create([Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5))], [Link("a", "b")]);

        await Fill(RenderView(copied), 1, 1, "Predecessors", 3, true);
        await Fill(RenderView(cleared), 0, 0, "Predecessors", 1);

        Assert.Equal(GanttDependencyType.StartToStart, copied.Snapshot.FindDependency("a", "c")!.Type);
        Assert.Equal(GanttDependencyType.StartToStart, copied.Snapshot.FindDependency("a", "d")!.Type);
        Assert.Empty(cleared.Snapshot.GetPredecessors("b"));
    }

    [Fact]
    public async Task FillingBelowTheLastRowAddsTasksAtTheEndInOneStep()
    {
        var gantt = Sample();
        gantt.Replace(gantt.Find("c")! with { Name = "Task 1" });
        gantt.ClearHistory();
        var view = RenderView(gantt);

        var result = await Fill(view, 4, 4, "Name", 7);

        var added = gantt.Snapshot.Tasks.Skip(5).ToList();
        Assert.True(result.Accepted);
        Assert.Equal(["Task 2", "Task 3", "Task 4"], added.Select(static x => x.Name));
        Assert.All(added, x => Assert.Equal((null, Nov(11)), (x.ParentId, DaysOf(gantt, x).Start)));
        gantt.Undo();
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task OneFillAddsAtMostAThousandTasks()
    {
        var gantt = Sample();
        var count = 0;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Filling, e => count = e.AddedRowCount));

        await Fill(view, 4, 4, "Name", 2000);

        Assert.Equal((1000, 1005), (count, gantt.Snapshot.Tasks.Length));
    }

    [Fact]
    public async Task TheFillingEventSeesTheRangeAndCanGiveTheValues()
    {
        var gantt = Steps();
        GanttFillingEventArgs? seen = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Filling, e =>
        {
            seen = e;
            e.Values = [["Mon"], [null], ["Wed"]];
        }));

        var result = await Fill(view, 0, 1, "Name", 4, true);

        Assert.True(result.Accepted);
        Assert.Equal(["a", "b"], seen!.SourceTaskIds);
        Assert.Equal(["c", "d"], seen.TargetTaskIds);
        Assert.Equal(["Name"], seen.ColumnIds);
        Assert.Equal((1, true), (seen.AddedRowCount, seen.Toggled));
        Assert.Equal(["Step 1", "Step 2", "Mon", "Ship", "Wed"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task FillingUpLooksAtTheRowsAboveInOrder()
    {
        var gantt = Create([Task("a", Nov(2), Nov(2)), Task("b", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2)) with { Name = "Step 3" }, Task("d", Nov(2), Nov(2)) with { Name = "Step 4" }]);
        GanttFillingEventArgs? seen = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Filling, e => seen = e));

        await Fill(view, 2, 3, "Name", 0);

        Assert.Equal(["c", "d"], seen!.SourceTaskIds);
        Assert.Equal(["a", "b"], seen.TargetTaskIds);
        Assert.Equal(0, seen.AddedRowCount);
        Assert.Equal(["Step 1", "Step 2", "Step 3", "Step 4"], gantt.Snapshot.Tasks.Select(static x => x.Name));
        await Fill(view, 2, 3, "Name", 0, true);
        Assert.Equal(["Step 3", "Step 4", "Step 3", "Step 4"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task TheFillingEventCanCancelWithAReason()
    {
        var gantt = Steps();
        var version = gantt.Snapshot.Version;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.Filling, static e =>
            {
                e.Cancel = true;
                e.Reason = "Locked";
            })
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Fill(view, 0, 1, "Name", 3);

        Assert.Equal((false, "Locked"), (result.Accepted, result.Reason));
        Assert.Equal(GanttOperation.Fill, rejected!.Operation);
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    [Fact]
    public async Task ATaskRemovedWhileFillingRefusesTheFill()
    {
        var gantt = Steps();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Filling, _ => gantt.Delete(["c"])));

        var result = await Fill(view, 0, 1, "Name", 3);

        Assert.Equal((false, "The schedule has changed. Try again."), (result.Accepted, result.Reason));
        Assert.Equal("Ship", gantt.Find("d")!.Name);
    }

    [Fact]
    public async Task AFillSentBeforeTheRowsChangedIsRefusedAndWritesNothing()
    {
        var gantt = Sample();
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, e => rejected = e));
        var stamp = Stamp(view);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var result = await view.InvokeAsync(() => view.Instance.FillAsync(1, 1, "Name", "Name", 2, false, stamp, 0, null));

        Assert.Equal((false, "The schedule has changed. Try again."), (result.Accepted, result.Reason));
        Assert.Equal(GanttOperation.Fill, rejected!.Operation);
        Assert.Equal(["g", "a", "b", "m", "c"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public async Task TheCellEventsAndTheCorrectorAreToldTheOperation()
    {
        var gantt = Steps();
        var operations = new List<GanttOperation>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.CellCommitting, e => operations.Add(e.Operation))
            .Add(static p => p.CellCommitted, e => operations.Add(e.Operation))
            .Add(static p => p.TaskCorrector, context =>
            {
                operations.Add(context.Operation);
                return context.After;
            }));

        await Fill(view, 1, 1, "Name", 2);
        await view.InvokeAsync(() => view.Instance.CommitCellAsync("c", "Name", "x", gantt.Snapshot.Version, 0, null));

        Assert.Equal([GanttOperation.Fill, GanttOperation.Fill, GanttOperation.Fill, GanttOperation.Cell, GanttOperation.Cell, GanttOperation.Cell], operations);
    }

    [Fact]
    public async Task CellsThatCannotBeTypedIntoAreSkipped()
    {
        var gantt = Sample();
        var group = gantt.Find("g")!;
        var view = RenderView(gantt);

        var result = await Fill(view, 1, 1, "Name", 0, false, "Start");

        var filled = gantt.Find("g")!;
        Assert.True(result.Accepted);
        Assert.Equal(("a", group.Start), (filled.Name, filled.Start));
    }

    [Fact]
    public async Task NothingIsFilledWithoutTheHandleOrInAReadOnlyView()
    {
        var gantt = Steps();
        var version = gantt.Snapshot.Version;
        var events = 0;
        var off = RenderView(gantt, parameters => parameters.Add(static p => p.FillHandleEnabled, false).Add(static p => p.Filling, _ => events++));
        var locked = RenderView(gantt, parameters => parameters.Add(static p => p.ReadOnly, true).Add(static p => p.Filling, _ => events++).Add(static p => p.CommitRejected, _ => events++));

        var first = await Fill(off, 0, 1, "Name", 3);
        var second = await Fill(locked, 0, 1, "Name", 3);
        var inside = await Fill(RenderView(gantt), 0, 1, "Name", 1);

        Assert.False(first.Accepted || second.Accepted || inside.Accepted);
        Assert.Equal((version, 0), (gantt.Snapshot.Version, events));
    }

    private static Gantt Steps() => Create(
        [
            Task("a", Nov(2), Nov(3)) with { Name = "Step 1", Progress = 10 },
            Task("b", Nov(4), Nov(5)) with { Name = "Step 2", Progress = 20 },
            Task("c", Nov(9), Nov(9)) with { Name = "Review" },
            Task("d", Nov(10), Nov(10)) with { Name = "Ship" }
        ]);

    private static Gantt Named(params string[] names) =>
        Create(names.Select(static (x, i) => Task(new string((char)('a' + i), 1), Nov(2), Nov(2)) with { Name = x }));

    private static void AllColumns(ComponentParameterCollectionBuilder<MusselGanttView> parameters) =>
        parameters.Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })]);

    private static Task<ScriptCommitResult> Fill(IRenderedComponent<MusselGanttView> view, int fromRow, int toRow, string column, int targetRow, bool toggled = false, string? toColumn = null) =>
        view.InvokeAsync(() => view.Instance.FillAsync(fromRow, toRow, column, toColumn ?? column, targetRow, toggled, Stamp(view), 0, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
