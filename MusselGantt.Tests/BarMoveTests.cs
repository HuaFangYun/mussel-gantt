namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class BarMoveTests : BunitContext
{
    private const string Changed = "The schedule has changed. Try again.";

    private const string NotAllowed = "This task can't be changed.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public BarMoveTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task DraggingASelectedBarMovesEverySelectedTaskByTheSameWorkingDaysAsOneStep()
    {
        var gantt = Plan();
        GanttTaskChangingEventArgs? changing = null;
        GanttTaskChangedEventArgs? changed = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskChanging, e => changing = e)
            .Add(static p => p.TaskChanged, e => changed = e));

        var result = await Move(view, "a", Nov(6), ["c", "a"]);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(10), Nov(12)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "g1"));
        Assert.Equal((GanttOperation.Move, GanttOperation.Move), (changing!.Operation, changed!.Operation));
        Assert.Equal(["a", "c"], changing.TaskIds);
        Assert.Equal<string>(["a", "c"], changing.Changes.UpdatedTasks.Order(StringComparer.Ordinal));
        Assert.Equal(["a", "c"], changed.TaskIds);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Undo, null, null));

        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "c"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task DraggingABarThatIsNotSelectedMovesOnlyThatBar()
    {
        var gantt = Plan();
        GanttTaskChangedEventArgs? changed = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskChanged, e => changed = e));

        var result = await Move(view, "d", Nov(16), ["a", "c"]);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(16), Nov(17)), DatesOf(gantt, "d"));
        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "c"));
        Assert.Equal(["d"], changed!.TaskIds);
    }

    [Fact]
    public async Task AGroupMovesOnceWithEverySubtaskEvenWhenASubtaskIsAlsoSelectedOrHidden()
    {
        var gantt = Plan();
        GanttTaskChangedEventArgs? changed = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskChanged, e => changed = e)
            .Add(static p => p.CollapsedIds, ["h"]));

        var result = await Move(view, "g1", Nov(6), ["g1", "g"]);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "g1"));
        Assert.Equal((Nov(9), Nov(12)), DatesOf(gantt, "h1"));
        Assert.Equal(["g"], changed!.TaskIds);
    }

    [Fact]
    public async Task ABarThatStartsOnANonWorkingDayLandsWhereItIsDroppedAndTheOthersMoveByTheWorkingDaysBetween()
    {
        var gantt = Plan();
        gantt.SetDates("d", S(Nov(7)), F(Nov(9)));
        var view = RenderView(gantt);

        var result = await Move(view, "d", Nov(10), ["c", "d"]);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(10), Nov(10)), DatesOf(gantt, "d"));
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "c"));
    }

    [Fact]
    public async Task CalendarDaysMoveEveryTaskByTheSameDays()
    {
        var gantt = Plan();
        var view = RenderView(gantt);

        var result = await Move(view, "a", Nov(7), ["a", "g"], true);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(7), Nov(8)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(9), Nov(10)), DatesOf(gantt, "g1"));
        Assert.Equal((Nov(10), Nov(14)), DatesOf(gantt, "h1"));
    }

    [Fact]
    public async Task ATaskHeldByItsDependencyStopsAtTheEarliestAllowedDayWhileTheOthersMoveOn()
    {
        var gantt = Create([Task("p", Nov(2), Nov(4)), Task("s", Nov(9), Nov(10)), Task("t", Nov(11), Nov(12))], [Link("p", "s")]);
        var view = RenderView(gantt);

        var result = await Move(view, "t", Nov(6), ["s", "t"]);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
        Assert.Equal((Nov(6), Nov(9)), DatesOf(gantt, "t"));
    }

    [Fact]
    public async Task TheMoveTargetsCarryTheCountAndTheShownRowsOfTheMovedBars()
    {
        var gantt = Plan();
        var view = RenderView(gantt);

        var apart = await Targets(view, "a", "a", "c");
        var group = await Targets(view, "g", "g", "d");
        var alone = await Targets(view, "g", "a", "c");
        var together = await Targets(view, "d", "c", "d");
        var leaf = await Targets(view, "g1", "a");
        view.Render(static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.CollapsedIds, ["h"]));
        var shown = await Targets(view, "g", "g", "d");
        var hidden = await Targets(view, "a", "a", "h1");
        var unshown = await Targets(view, "h1");

        Assert.Equal((2, 2, 1, 2, 1, 1), (apart.Count, group.Count, alone.Count, together.Count, leaf.Count, hidden.Count));
        Assert.Null(apart.Reason);
        Assert.Equal([new ScriptRange(0, 0), new ScriptRange(5, 5)], apart.Rows);
        Assert.Equal([new ScriptRange(1, 4), new ScriptRange(6, 6)], group.Rows);
        Assert.Equal([new ScriptRange(1, 4)], alone.Rows);
        Assert.Equal([new ScriptRange(5, 6)], together.Rows);
        Assert.Equal([new ScriptRange(2, 2)], leaf.Rows);
        Assert.Equal([new ScriptRange(2, 4), new ScriptRange(6, 6)], shown.Rows);
        Assert.Equal([new ScriptRange(1, 1)], hidden.Rows);
        Assert.Equal((1, 0), (unshown.Count, unshown.Rows.Count));
    }

    [Fact]
    public async Task ATaskThatDoesNotAllowDatesRefusesTheWholeMoveAtTheStartAndAtTheEnd()
    {
        var gantt = Plan();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "h1" ? GanttTaskPermissions.Progress : GanttTaskPermissions.All));

        var selected = await Targets(view, "a", "a", "g");
        var group = await Targets(view, "g", "a");
        var free = await Targets(view, "a", "a", "c");
        var result = await Move(view, "a", Nov(6), ["a", "g"]);
        var single = await Move(view, "g", Nov(6), [], seen: result.Rejections);

        Assert.Equal((2, NotAllowed), (selected.Count, selected.Reason));
        Assert.Empty(selected.Rows);
        Assert.Equal((1, NotAllowed), (group.Count, group.Reason));
        Assert.Null(free.Reason);
        Assert.Equal((false, NotAllowed), (result.Accepted, result.Reason));
        Assert.Equal((false, NotAllowed), (single.Accepted, single.Reason));
        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "g1"));
    }

    [Fact]
    public async Task AGoneTaskIsRefusedAsAChange()
    {
        var gantt = Plan();
        var view = RenderView(gantt);
        gantt.Delete(["d"]);

        var targets = await Targets(view, "d", "d", "a");
        var result = await Move(view, "d", Nov(16), ["d", "a"]);

        Assert.Equal((0, Changed), (targets.Count, targets.Reason));
        Assert.Empty(targets.Rows);
        Assert.Equal((false, Changed), (result.Accepted, result.Reason));
        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "a"));
    }

    [Fact]
    public async Task AChangeOfAMovedTaskAfterTheDragStartedRefusesTheMoveButOtherChangesDoNot()
    {
        var gantt = Plan();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;
        gantt.SetDates("h1", S(Nov(16)), F(Nov(17)));

        var stale = await Move(view, "a", Nov(6), ["a", "g"], version: version);
        var other = await Move(view, "a", Nov(6), ["a", "c"], version: version, seen: stale.Rejections);

        Assert.Equal((false, Changed), (stale.Accepted, stale.Reason));
        Assert.True(other.Accepted);
        Assert.Equal((Nov(10), Nov(12)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "g1"));
    }

    [Fact]
    public async Task TheBeforeEventRefusesTheWholeMove()
    {
        var gantt = Plan();
        var version = gantt.Snapshot.Version;
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskChanging, static e =>
        {
            e.Cancel = e.TaskIds.Count > 1;
            e.Reason = "Locked";
        }));

        var result = await Move(view, "a", Nov(6), ["a", "c"]);

        Assert.Equal((false, "Locked"), (result.Accepted, result.Reason));
        Assert.Equal(version, gantt.Snapshot.Version);
        Assert.Equal((Nov(4), Nov(5)), DatesOf(gantt, "c"));
    }

    private static Gantt Plan()
    {
        var gantt = Create(
            [
                Task("a", Nov(2), Nov(3)),
                Task("g", Nov(4), Nov(4)),
                Task("g1", Nov(4), Nov(5), "g"),
                Task("h", Nov(5), Nov(5), "g"),
                Task("h1", Nov(5), Nov(9), "h"),
                Task("c", Nov(4), Nov(5)),
                Task("d", Nov(12), Nov(13))
            ]);
        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(11), Kind = GanttDayKind.NonWorking }] });
        gantt.ClearHistory();
        return gantt;
    }

    private static Task<ScriptMove> Targets(IRenderedComponent<MusselGanttView> view, string id, params string[] selected) =>
        view.InvokeAsync(() => view.Instance.MoveTargets(id, new GanttSelection { TaskIds = selected }));

    private static Task<ScriptCommitResult> Move(IRenderedComponent<MusselGanttView> view, string id, DateOnly date, string[] selected, bool calendarDays = false, long? version = null, int seen = 0) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Move, id, date.DayNumber, calendarDays, version ?? view.Instance.Gantt.Snapshot.Version, seen, new GanttSelection { TaskIds = selected }));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
