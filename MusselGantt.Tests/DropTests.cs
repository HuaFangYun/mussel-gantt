namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class DropTests : BunitContext
{
    private const string Changed = "The schedule has changed. Try again.";

    private const string NotAllowed = "This change is not allowed for the task.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public DropTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task ADroppedTaskGoesAfterTheRowAboveTheLineWithTheNameColorAndLengthOfTheSource()
    {
        var gantt = Tree();
        GanttTaskAddingEventArgs? adding = null;
        GanttTaskAddedEventArgs? added = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskAdding, e => adding = e)
            .Add(static p => p.TaskAdded, e => added = e));

        var result = await Drop(view, RowOf(view, "a"), Nov(12).DayNumber);

        Assert.True(result.Accepted);
        var task = gantt.Find(result.Id!)!;
        Assert.Equal(["a", task.Id, "b"], Children(gantt, "g"));
        Assert.Equal(("Work", "#eb6834", GanttTaskKind.Task), (task.Name, task.Color, task.Kind));
        Assert.Equal((S(Nov(12)), F(Nov(16))), (task.Start, task.Finish));
        Assert.Equal((GanttOperation.Drop, "w1", "Work"), (adding!.Operation, adding.Value, adding.Task.Name));
        Assert.Equal((GanttOperation.Drop, "w1", task.Id), (added!.Operation, added.Value, added.Task.Id));
        Assert.Equal((task.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));

        await Execute(view, GanttCommands.Undo);

        Assert.Equal(["a", "b"], Children(gantt, "g"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task AnExpandedGroupTakesTheDropFirstACollapsedOneHasItNextAndTheTopAndTheEmptyRowAreTheEnds()
    {
        var gantt = Tree();
        var view = RenderView(gantt);

        var first = await Drop(view, RowOf(view, "g"), Nov(12).DayNumber);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("h"));
        var next = await Drop(view, RowOf(view, "h"), Nov(12).DayNumber);
        var top = await Drop(view, -1, Nov(12).DayNumber);
        var end = await Drop(view, LastRow(view), Nov(12).DayNumber);

        Assert.Equal([first.Id, "a", "b"], Children(gantt, "g"));
        Assert.Equal([top.Id, "x", "g", "h", next.Id, "y", end.Id], Children(gantt, null));
        Assert.Equal(["c", "k"], Children(gantt, "h"));
    }

    [Fact]
    public async Task TheRowsUnderATaskThatDoesNotAllowOtherChangesRefuseTheDrop()
    {
        var gantt = Tree();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "g" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var external = view.Instance.ExternalRows(Stamp(view));
        var refused = await Drop(view, RowOf(view, "a"), Nov(12).DayNumber);
        var placed = await Drop(view, RowOf(view, "x"), Nov(12).DayNumber, seen: refused.Rejections);

        Assert.Equal([new ScriptRefusal(1, 3, NotAllowed)], external.Refused);
        Assert.Empty(external.Calendars);
        Assert.Equal((false, NotAllowed), (refused.Accepted, refused.Reason));
        Assert.True(placed.Accepted);
        Assert.Equal(["a", "b"], Children(gantt, "g"));
    }

    [Fact]
    public async Task ADropOnRowsThatChangedSinceTheDragStartedIsRefused()
    {
        var gantt = Tree();
        var view = RenderView(gantt);
        var stamp = Stamp(view);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var stale = await Drop(view, RowOf(view, "x"), Nov(12).DayNumber, stamp: stamp);
        var beyond = await Drop(view, LastRow(view) + 1, Nov(12).DayNumber, seen: stale.Rejections);

        Assert.Same(MusselGanttView.NoExternal, view.Instance.ExternalRows(stamp));
        Assert.Equal((Changed, Changed), (stale.Reason, beyond.Reason));
        Assert.Equal(8, gantt.Snapshot.Tasks.Length);
    }

    [Theory]
    [InlineData("readOnly")]
    [InlineData("off")]
    [InlineData("table")]
    public async Task AReadOnlyViewAViewWithoutTheTimelineAndAViewWithDropsOffTakeNoTask(string kind)
    {
        var gantt = Tree();
        var view = RenderView(gantt, parameters => _ = kind switch
        {
            "readOnly" => parameters.Add(static p => p.ReadOnly, true),
            "off" => parameters.Add(static p => p.DropEnabled, false),
            _ => parameters.Add(static p => p.Layout, GanttLayout.Table)
        });

        var result = await Drop(view, 0, Nov(12).DayNumber);

        Assert.Same(MusselGanttView.NoExternal, view.Instance.ExternalRows(Stamp(view)));
        Assert.Equal((false, NotAllowed), (result.Accepted, result.Reason));
        Assert.Equal(8, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public void TheStateTellsTheScriptWhetherTheViewTakesTasks()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Tree());

        var initial = (JsonElement)module.Invocations["attach"][0].Arguments[3]!;
        view.Render(static parameters => parameters.Add(static p => p.DropEnabled, false));
        var state = (JsonElement)controller.Invocations["setState"][^1].Arguments[0]!;

        Assert.True(initial.GetProperty("state").GetProperty("drops").GetBoolean());
        Assert.False(state.GetProperty("drops").GetBoolean());
    }

    [Fact]
    public async Task TheLengthCountsWorkingTimeFromTheNextWorkingDayAndAltCountsCalendarTime()
    {
        var view = RenderView(Tree());

        var days = await Dropped(view, Item(3), Nov(12).DayNumber);
        var weekend = await Dropped(view, Item(3), Nov(14).DayNumber);
        var alt = await Dropped(view, Item(3), Nov(14).DayNumber, true);
        var hours = await Dropped(view, Item(6, GanttDurationUnit.WorkingHours), Nov(12).DayNumber);
        var minutes = await Dropped(view, Item(90, GanttDurationUnit.WorkingMinutes), Nov(14).DayNumber);
        var elapsed = await Dropped(view, Item(6, GanttDurationUnit.WorkingHours), Nov(12).DayNumber, true);

        Assert.Equal((S(Nov(12)), F(Nov(16))), (days.Start, days.Finish));
        Assert.Equal((S(Nov(16)), F(Nov(18))), (weekend.Start, weekend.Finish));
        Assert.Equal((S(Nov(14)), F(Nov(16))), (alt.Start, alt.Finish));
        Assert.Equal((S(Nov(12)), At(Nov(12), 15)), (hours.Start, hours.Finish));
        Assert.Equal((S(Nov(16)), At(Nov(16), 9, 30)), (minutes.Start, minutes.Finish));
        Assert.Equal((S(Nov(12)), At(Nov(12), 14)), (elapsed.Start, elapsed.Finish));
    }

    [Fact]
    public async Task ASourceWithoutAUsableLengthTakesOneWorkingDayAndZeroMakesAMilestone()
    {
        var view = RenderView(Tree());

        var none = await Dropped(view, Item(null), Nov(12).DayNumber);
        var negative = await Dropped(view, Item(-2), Nov(12).DayNumber);
        var zero = await Dropped(view, Item(0), Nov(14).DayNumber);
        var rounded = await Dropped(view, Item(0.4, GanttDurationUnit.WorkingMinutes), Nov(12).DayNumber);

        Assert.Equal((S(Nov(12)), F(Nov(12)), GanttTaskKind.Task), (none.Start, none.Finish, none.Kind));
        Assert.Equal((S(Nov(12)), F(Nov(12)), GanttTaskKind.Task), (negative.Start, negative.Finish, negative.Kind));
        Assert.Equal((F(Nov(16)), F(Nov(16)), GanttTaskKind.Milestone), (zero.Start, zero.Finish, zero.Kind));
        Assert.Equal((F(Nov(12)), F(Nov(12)), GanttTaskKind.Milestone), (rounded.Start, rounded.Finish, rounded.Kind));
    }

    [Fact]
    public async Task AtTheHourPrecisionTheStartSnapsToWorkingTimeAndAltKeepsTheTime()
    {
        var gantt = Create([new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 10), Finish = At(Nov(3), 15) }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 240));

        var hours = await Dropped(view, Item(1.5, GanttDurationUnit.WorkingHours), TimePlace.Minutes(At(Nov(4), 7)));
        var none = await Dropped(view, Item(null), TimePlace.Minutes(At(Nov(4), 7)));
        var shown = await Dropped(view, Item(2), TimePlace.Minutes(At(Nov(4), 10)));
        var day = await Dropped(view, Item(1, GanttDurationUnit.WorkingDays), TimePlace.Minutes(At(Nov(4), 10)));
        var alt = await Dropped(view, Item(1, GanttDurationUnit.WorkingDays), TimePlace.Minutes(At(Nov(4), 7)), true);
        var elapsed = await Dropped(view, Item(2, GanttDurationUnit.WorkingHours), TimePlace.Minutes(At(Nov(4), 11)), true);

        Assert.Equal((At(Nov(4), 8), At(Nov(4), 9, 30)), (hours.Start, hours.Finish));
        Assert.Equal((At(Nov(4), 8), At(Nov(4), 9)), (none.Start, none.Finish));
        Assert.Equal((At(Nov(4), 10), At(Nov(4), 12)), (shown.Start, shown.Finish));
        Assert.Equal((At(Nov(4), 10), At(Nov(5), 10)), (day.Start, day.Finish));
        Assert.Equal((At(Nov(4), 7), At(Nov(5), 7)), (alt.Start, alt.Finish));
        Assert.Equal((At(Nov(4), 11), At(Nov(4), 13)), (elapsed.Start, elapsed.Finish));
    }

    [Fact]
    public async Task OnTheResourceViewTheTaskGoesToTheResourceOfTheRowAtTheEndOfTheTopLevel()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        var kim = await Drop(view, 2, Nov(12).DayNumber);
        var team = await Drop(view, 0, Nov(12).DayNumber);
        var unassigned = await Drop(view, ResourceRowOf(view, string.Empty), Nov(12).DayNumber);

        Assert.Equal(("p1:100", "t:100", string.Empty), (Assigned(gantt, kim.Id!), Assigned(gantt, team.Id!), Assigned(gantt, unassigned.Id!)));
        Assert.Equal(["g", "m", "u", kim.Id!, team.Id!, unassigned.Id!], Children(gantt, null));
        Assert.Equal((unassigned.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));
    }

    [Fact]
    public async Task TheTotalRowRefusesTheDropAndAResourceWithItsOwnCalendarPlacesTheTaskOnIt()
    {
        var gantt = Staffed();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "monToWed", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Thursday }, new GanttCalendarWeekDay { Day = DayOfWeek.Friday }, new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }] }], GanttCalendar.Default.Id);
        gantt.Replace(gantt.Snapshot.FindResource("solo")! with { CalendarId = "monToWed" });
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.ShowTotalRow, true));
        var snapshot = gantt.Snapshot;
        var solo = ResourceRowOf(view, "solo");

        var external = view.Instance.ExternalRows(Stamp(view));
        var total = await Drop(view, 0, Nov(12).DayNumber);
        var placed = await Drop(view, solo, Nov(12).DayNumber, seen: total.Rejections);

        Assert.Equal([new ScriptRefusal(0, 0, NotAllowed)], external.Refused);
        int[] calendars = [.. Enumerable.Range(0, 11).Select(i => i == solo ? 0 : -1)];
        Assert.Equal(calendars, external.Calendars);
        var definition = Assert.Single(external.Definitions);
        var expected = MusselGanttView.CalendarOf(snapshot.WorkOf(snapshot.Find("u")! with { Assignments = [new GanttAssignment("solo")] }));
        Assert.Equal(ScriptJson.ToElement(expected).GetRawText(), ScriptJson.ToElement(definition).GetRawText());
        Assert.Equal((false, NotAllowed), (total.Accepted, total.Reason));
        var task = gantt.Find(placed.Id!)!;
        Assert.Equal(("solo:100", S(Nov(16)), F(Nov(18))), (Assigned(gantt, task.Id), task.Start, task.Finish));
    }

    [Fact]
    public async Task TheCorrectorAndTheEventsSeeTheValueOfTheSourceAndTheEmptyRowGivesNone()
    {
        var gantt = Tree();
        var contexts = new List<(GanttOperation, string?, bool)>();
        var events = new List<(GanttOperation, string?)>();
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, context =>
            {
                contexts.Add((context.Operation, context.Value, context.Before is null));
                return context.After with { Notes = context.Value };
            })
            .Add(static p => p.TaskAdding, e => events.Add((e.Operation, e.Value)))
            .Add(static p => p.TaskAdded, e => events.Add((e.Operation, e.Value))));

        var dropped = await Drop(view, 0, Nov(12).DayNumber);
        var drawn = await view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(Nov(16).DayNumber, Nov(18).DayNumber, false, 0, null));

        (GanttOperation, string?, bool)[] corrected = [(GanttOperation.Drop, "w1", true), (GanttOperation.AddTask, null, true)];
        (GanttOperation, string?)[] raised = [(GanttOperation.Drop, "w1"), (GanttOperation.Drop, "w1"), (GanttOperation.AddTask, null), (GanttOperation.AddTask, null)];
        Assert.Equal(corrected, contexts);
        Assert.Equal(raised, events);
        Assert.Equal(("w1", null), (gantt.Find(dropped.Id!)!.Notes, gantt.Find(drawn.Id!)!.Notes));
    }

    [Fact]
    public async Task TheBeforeEventCanRefuseADrop()
    {
        var gantt = Tree();
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskAdding, static e =>
            {
                e.Cancel = true;
                e.Reason = "Locked";
            })
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Drop(view, 0, Nov(12).DayNumber);

        Assert.Equal((false, "Locked"), (result.Accepted, result.Reason));
        Assert.Equal((GanttOperation.Drop, GanttReasonKind.App), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Equal(8, gantt.Snapshot.Tasks.Length);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task ALengthOrADateOutOfRangeIsRefused()
    {
        var gantt = Tree();
        var kinds = new List<GanttReasonKind>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, e => kinds.Add(e.Reason.Kind)));

        var hourly = RenderView(gantt, parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.CommitRejected, e => kinds.Add(e.Reason.Kind)));

        var longer = await Drop(view, 0, Nov(12).DayNumber, Item(Dates.MaxDuration + 1));
        var last = await Drop(view, 0, DateOnly.MaxValue.DayNumber, seen: longer.Rejections);
        var beyond = await Drop(view, 0, Int64.MaxValue, seen: last.Rejections);
        var minute = await Drop(hourly, 0, (DateTime.MaxValue.Ticks / TimeSpan.TicksPerMinute) + 1, Item(0), true);

        Assert.Equal((false, false, false, false), (longer.Accepted, last.Accepted, beyond.Accepted, minute.Accepted));
        Assert.Equal([GanttReasonKind.OutOfRange, GanttReasonKind.OutOfRange, GanttReasonKind.OutOfRange, GanttReasonKind.OutOfRange], kinds);
        Assert.Equal(8, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public async Task AnUnsafeColorIsLeftOutAndASourceWithoutANameGivesAnEmptyName()
    {
        var view = RenderView(Tree());

        var task = await Dropped(view, new ScriptDropItem(null, null, "red; position: fixed", 3, null), Nov(12).DayNumber);

        Assert.Equal((string.Empty, null), (task.Name, task.Color));
    }

    [Fact]
    public async Task AFilterDoesNotStopADrop()
    {
        var gantt = Tree();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "x" or "y"));

        var result = await Drop(view, RowOf(view, "x"), Nov(12).DayNumber);

        Assert.True(result.Accepted);
        Assert.Equal(["x", result.Id, "g", "h", "y"], Children(gantt, null));
    }

    private static Gantt Tree() => Create(
        [
            Task("x", Nov(2), Nov(3)),
            Task("g", Nov(4), Nov(4)),
            Task("a", Nov(4), Nov(5), "g"),
            Task("b", Nov(6), Nov(9), "g"),
            Task("h", Nov(10), Nov(10)),
            Task("c", Nov(10), Nov(11), "h"),
            Task("k", Nov(12), Nov(13), "h"),
            Task("y", Nov(2), Nov(3))
        ]);

    private static Gantt Staffed()
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "t", Name = "Team" });
            gantt.Add(new GanttResource { Id = "p1", Name = "Kim", ParentId = "t" });
            gantt.Add(new GanttResource { Id = "p2", Name = "Lee", ParentId = "t" });
            gantt.Add(new GanttResource { Id = "solo", Name = "Solo" });
            gantt.Add(Task("g", Nov(2), Nov(2)) with { Assignments = [new GanttAssignment("p2")] });
            gantt.Add(Task("a", Nov(2), Nov(6), "g") with { Assignments = [new GanttAssignment("p1")] });
            gantt.Add(Task("b", Nov(4), Nov(9), "g") with { Assignments = [new GanttAssignment("p1"), new GanttAssignment("p2", 50)] });
            gantt.Add(Milestone("m", Nov(10)) with { Assignments = [new GanttAssignment("p2")] });
            gantt.Add(Task("u", Nov(2), Nov(3)));
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static ScriptDropItem Item(double? duration, GanttDurationUnit? unit = null) => new("w1", "Work", "#eb6834", duration, unit);

    private static Task<ScriptCommitResult> Drop(IRenderedComponent<MusselGanttView> view, int row, long start, ScriptDropItem? item = null, bool calendarDays = false, int? stamp = null, int seen = 0) =>
        view.InvokeAsync(() => view.Instance.CommitDropAsync(item ?? Item(3), start, calendarDays, row, stamp ?? Stamp(view), seen, null));

    private static async Task<GanttTask> Dropped(IRenderedComponent<MusselGanttView> view, ScriptDropItem item, long start, bool calendarDays = false)
    {
        var result = await Drop(view, 0, start, item, calendarDays).ConfigureAwait(true);
        Assert.True(result.Accepted, result.Reason);
        return view.Instance.Gantt.Find(result.Id!)!;
    }

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private static string[] Children(Gantt gantt, string? parentId) =>
        [.. (parentId is null ? gantt.Snapshot.TopLevel : gantt.Snapshot.GetChildren(parentId)).Select(static x => x.Id)];

    private static string Assigned(Gantt gantt, string id) =>
        String.Join(",", gantt.Find(id)!.Assignments.Select(static x => String.Create(CultureInfo.InvariantCulture, $"{x.ResourceId}:{x.Units}")));

    private static int LastRow(IRenderedComponent<MusselGanttView> view) => Number(view.Find(".mussel-gantt").GetAttribute("data-rows")) - 1;

    private static int RowOf(IRenderedComponent<MusselGanttView> view, string id) =>
        Number(view.Find($".mussel-gantt-table .mussel-gantt-row[data-id='{id}']").GetAttribute("aria-rowindex")) - 2;

    private static int ResourceRowOf(IRenderedComponent<MusselGanttView> view, string resource) =>
        Number(view.Find($".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource[data-resource='{resource}']").GetAttribute("aria-rowindex")) - 2;

    private static int Number(string? text) => Int32.Parse(text!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
