namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ConstraintViewTests : BunitContext
{
    private const string NotAllowed = "This task can't be changed.";

    private const string FixedByConstraint = "This task's date is fixed by its constraint.";

    private const string FixedByMode = "The start date can't be changed because the task mode is As Soon As Possible.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public ConstraintViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheTypeTakesTheDateOfItsEndAndTheDateMovesTheTask()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var type = await Commit(view, "c", "Constraint", "snet");
        Assert.Equal(new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(11))), gantt.Find("c")!.Constraint);
        Assert.Equal((Nov(11), Nov(13)), DatesOf(gantt, "c"));

        var date = await Commit(view, "c", "ConstraintDate", "11/16/2026", type.Rejections);
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "c"));

        var finish = await Commit(view, "c", "Constraint", "Must Finish On", date.Rejections);
        Assert.Equal(new GanttConstraint(GanttConstraintType.MustFinishOn, F(Nov(18))), gantt.Find("c")!.Constraint);

        var same = await Commit(view, "c", "Constraint", "MustFinishOn", finish.Rejections);
        var cleared = await Commit(view, "c", "Constraint", string.Empty, same.Rejections);

        Assert.All([type, date, finish, same, cleared], static x => Assert.True(x.Accepted));
        Assert.Null(gantt.Find("c")!.Constraint);
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "c"));
    }

    [Fact]
    public async Task UnreadableTypesAndDatesWithoutATypeAreRefused()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var unreadable = await Commit(view, "c", "Constraint", "soon");
        var date = await Commit(view, "c", "ConstraintDate", "11/16/2026", unreadable.Rejections);
        var group = await Commit(view, "g", "Constraint", "SNET", date.Rejections);

        Assert.Equal((false, "The value 'soon' can't be read."), (unreadable.Accepted, unreadable.Reason));
        Assert.Equal((false, NotAllowed), (date.Accepted, date.Reason));
        Assert.Equal((false, NotAllowed), (group.Accepted, group.Reason));
        Assert.Null(gantt.Find("c")!.Constraint);
        Assert.Null(gantt.Find("g")!.Constraint);
    }

    [Fact]
    public void ConstraintCellsShowTheirTextAndAreLockedWhereTheyCannotBeWritten()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(2))) },
                Task("a", Nov(2), Nov(4), "g"),
                Task("c", Nov(9), Nov(10)) with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(13))) },
                Task("d", Nov(9), Nov(10))
            ],
            []);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "d" ? GanttTaskPermissions.All & ~GanttTaskPermissions.Constraints : GanttTaskPermissions.All));

        var rows = view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").ToDictionary(static x => x.GetAttribute("data-id")!);
        var type = rows["c"].QuerySelector("[data-col='Constraint']")!;
        var date = rows["c"].QuerySelector("[data-col='ConstraintDate']")!;

        Assert.Equal(("Finish No Later Than", "Finish No Later Than"), (type.TextContent, type.GetAttribute("data-edit")));
        Assert.Equal(("11/13/2026", Nov(13).DayNumber.ToString(CultureInfo.InvariantCulture)), (date.GetAttribute("data-edit"), date.GetAttribute("data-day")));
        Assert.False(type.HasAttribute("aria-readonly"));
        Assert.False(date.HasAttribute("aria-readonly"));
        Assert.Equal(string.Empty, rows["g"].QuerySelector("[data-col='Constraint']")!.TextContent);
        Assert.True(rows["g"].QuerySelector("[data-col='Constraint']")!.HasAttribute("aria-readonly"));
        Assert.True(rows["a"].QuerySelector("[data-col='ConstraintDate']")!.HasAttribute("aria-readonly"));
        Assert.False(rows["a"].QuerySelector("[data-col='Constraint']")!.HasAttribute("aria-readonly"));
        Assert.True(rows["d"].QuerySelector("[data-col='Constraint']")!.HasAttribute("aria-readonly"));
    }

    [Fact]
    public async Task PastingTheTypeAndTheDateTogetherSetsBothAndDeleteClearsThem()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var pasted = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(4, "Constraint", [["MSO", "11/16/2026"]], Stamp(view), 0, null));
        Assert.True(pasted.Accepted);
        Assert.Equal(new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(16))), gantt.Find("c")!.Constraint);
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "c"));
        Assert.Equal("Must Start On\t11/16/2026\r\n", view.Instance.CopyCells(4, 4, "Constraint", "ConstraintDate"));

        var cleared = await view.InvokeAsync(() => view.Instance.ClearCellsAsync(4, 4, "Constraint", "ConstraintDate", Stamp(view), pasted.Rejections, null));

        Assert.True(cleared.Accepted);
        Assert.Null(gantt.Find("c")!.Constraint);
    }

    [Fact]
    public async Task WritesThatMoveAFixedEndAreRefusedWithTheReason()
    {
        var gantt = Create([Task("s", Nov(9), Nov(11)) with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(9))) }], []);
        var view = RenderView(gantt);

        var cell = await Commit(view, "s", "Start", "11/10/2026");
        var drag = await Move(view, "s", Nov(12), cell.Rejections);
        var finish = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Finish, "s", Nov(12).DayNumber, false, gantt.Snapshot.Version, drag.Rejections, null));

        Assert.Equal((false, FixedByConstraint), (cell.Accepted, cell.Reason));
        Assert.Equal((false, FixedByConstraint), (drag.Accepted, drag.Reason));
        Assert.True(finish.Accepted);
        Assert.Equal((Nov(9), Nov(12)), DatesOf(gantt, "s"));
    }

    [Fact]
    public async Task AnEarlierStartHeldAtTheConstraintDateChangesNothing()
    {
        var gantt = Create([Task("s", Nov(9), Nov(11)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) }], []);
        var version = gantt.Snapshot.Version;
        var events = new List<string>();
        gantt.Changed += (_, _) => events.Add("Changed");
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskChanging, _ => events.Add("TaskChanging"))
            .Add(static p => p.TaskChanged, _ => events.Add("TaskChanged"))
            .Add(static p => p.CellCommitting, _ => events.Add("CellCommitting"))
            .Add(static p => p.CellCommitted, _ => events.Add("CellCommitted")));

        var drag = await Move(view, "s", Nov(4), 0);
        var cell = await Commit(view, "s", "Start", "11/4/2026", drag.Rejections);

        Assert.Equal((true, version), (drag.Accepted, drag.Version));
        Assert.Equal((true, version), (cell.Accepted, cell.Version));
        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "s"));
        Assert.Empty(events);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task TheModeCellTakesAsSoonAsPossibleAndItsStartCannotBeMoved()
    {
        var gantt = Create([Task("p", Nov(2), Nov(4)), Task("s", Nov(9), Nov(10))], [Link("p", "s")]);
        var view = RenderView(gantt);

        var mode = await Commit(view, "s", "Mode", "as soon as possible");
        Assert.True(mode.Accepted);
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "s"));
        var cell = view.Find(".mussel-gantt-table .mussel-gantt-row[data-id='s'] [data-col='Mode']");
        Assert.Equal(GanttTexts.English.Modes[GanttTaskMode.AsSoonAsPossible], cell.GetAttribute("aria-label"));
        Assert.Equal(ModeMarks.Asap, cell.QuerySelector("svg path")!.GetAttribute("d"));

        var drag = await Move(view, "s", Nov(9), mode.Rejections);
        var start = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Start, "s", Nov(4).DayNumber, false, gantt.Snapshot.Version, drag.Rejections, null));
        var finish = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Finish, "s", Nov(9).DayNumber, false, gantt.Snapshot.Version, start.Rejections, null));

        Assert.Equal((false, FixedByMode), (drag.Accepted, drag.Reason));
        Assert.Equal((false, FixedByMode), (start.Accepted, start.Reason));
        Assert.True(finish.Accepted);
        Assert.Equal((Nov(5), Nov(9)), DatesOf(gantt, "s"));
    }

    [Fact]
    public void TheTimelineMarksConstraintsOnTheSideTheyGuardAndViolatedOnesTurnRed()
    {
        var gantt = Create(
            [
                Task("lower", Nov(9), Nov(10)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) },
                Task("upper", Nov(9), Nov(10)) with { Constraint = new GanttConstraint(GanttConstraintType.FinishNoLaterThan, F(Nov(13))) },
                Task("fixed", Nov(9), Nov(10)) with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, S(Nov(9))) },
                Task("bad", Nov(2), Nov(3)) with { Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) },
                Task("g", Nov(2), Nov(2)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(2))) },
                Task("a", Nov(2), Nov(3), "g")
            ],
            []);
        var view = RenderView(gantt);
        var axis = view.Instance.Axis;
        var start = axis.X(Nov(9));
        var end = axis.XEnd(Nov(13));

        Assert.Equal($"M{Svg.Number(start + 4)} 3H{Svg.Number(start)}V25H{Svg.Number(start + 4)}", Mark(view, "lower").GetAttribute("d"));
        Assert.Equal($"M{Svg.Number(end - 4)} 3H{Svg.Number(end)}V25H{Svg.Number(end - 4)}", Mark(view, "upper").GetAttribute("d"));
        Assert.Equal($"M{Svg.Number(start - 4)} 3H{Svg.Number(start + 4)}M{Svg.Number(start)} 3V25M{Svg.Number(start - 4)} 25H{Svg.Number(start + 4)}", Mark(view, "fixed").GetAttribute("d"));
        Assert.Equal("mussel-gantt-constraint", Mark(view, "lower").GetAttribute("class"));
        Assert.Equal("mussel-gantt-constraint mussel-gantt-constraint-bad", Mark(view, "bad").GetAttribute("class"));
        Assert.Empty(view.FindAll(".mussel-gantt-bars .mussel-gantt-task[data-id='g'] .mussel-gantt-constraint"));
        Assert.EndsWith("\nStart No Earlier Than: Mon 11/9/2026", Tooltip(view, "lower"), StringComparison.Ordinal);
        Assert.Contains("\nThe start date is before Mon 11/9/2026 (Start No Earlier Than).", Tooltip(view, "bad"), StringComparison.Ordinal);
        Assert.DoesNotContain("Start No Earlier Than", Tooltip(view, "g"), StringComparison.Ordinal);
    }

    private static AngleSharp.Dom.IElement Mark(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] path.mussel-gantt-constraint");

    private static string Tooltip(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] title").TextContent;

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private static Task<ScriptCommitResult> Move(IRenderedComponent<MusselGanttView> view, string id, DateOnly date, int rejections) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Move, id, date.DayNumber, false, view.Instance.Gantt.Snapshot.Version, rejections, new GanttSelection { TaskIds = [id] }));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })]);
            configure?.Invoke(parameters);
        });
}
