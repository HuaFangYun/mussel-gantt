namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ResourceViewTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public ResourceViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void TheResourceRowsNestTeamsPeopleAndTheirLeafTasksAndEndWithTheUnassignedRow()
    {
        var layout = ByResource(Staffed().Snapshot);

        Assert.Equal(["R:t:0", "R:p1:1", "a:2", "b:2", "R:p2:1", "b:2", "m:2", "R:solo:0", "U:0", "u:1"], Describe(layout));
        Assert.Equal((true, true, false, false), (layout.IsParentAt(0), layout.IsParentAt(1), layout.IsParentAt(7), layout.IsParentAt(8)));
        Assert.Equal((3, -1), (layout.AnchorOf(layout.Snapshot.RowOf("b")), layout.AnchorOf(layout.Snapshot.RowOf("g"))));
        Assert.True(layout.Uniform);
        Assert.Equal(10, layout.TotalUnits);
        Assert.Equal(0, layout.LinkCount);
        Assert.False(layout.CanToggle(layout.Snapshot.RowOf("g")));
    }

    [Fact]
    public void ACollapsedPersonStacksOverlappingTasksIntoLanesAndGrowsTheRow()
    {
        var layout = new RowLayout(Staffed().Snapshot, new RowOptions(["p1"]) { ByResource = true, Total = true });

        Assert.Equal(["T:0", "R:t:0", "R:p1:1", "R:p2:1", "b:2", "m:2", "R:solo:0", "U:0", "u:1"], Describe(layout));
        Assert.Equal([(1, 0), (2, 1)], layout.LanesAt(2));
        Assert.False(layout.Uniform);
        Assert.Equal(10, layout.TotalUnits);
        Assert.Equal((2, 2, 4), (layout.Top(2), layout.UnitsAt(2), layout.Top(3)));
        Assert.Equal((2, 2, 3), (layout.IndexAtUnit(2), layout.IndexAtUnit(3), layout.IndexAtUnit(4)));
        Assert.Equal([(2, 2)], layout.TallRows());
        Assert.Equal((2, 4), (layout.AnchorOf(layout.Snapshot.RowOf("a")), layout.AnchorOf(layout.Snapshot.RowOf("b"))));
        Assert.Equal((-1, 4), (layout.IndexOf("a"), layout.IndexOf("b")));
    }

    [Fact]
    public void LanesFollowTheDrawnDaysInTheDayPrecisionAndTheTimesInTheHourPrecision()
    {
        var gantt = new Gantt();
        gantt.Add(new GanttResource { Id = "r", Name = "R" });
        gantt.Add(Task("am", Nov(2), Nov(2)) with { Finish = At(Nov(2), 12), Assignments = [new GanttAssignment("r")] });
        gantt.Add(Task("pm", Nov(2), Nov(2)) with { Start = At(Nov(2), 13), Assignments = [new GanttAssignment("r")] });
        gantt.Add(Milestone("m", Nov(2)) with { Assignments = [new GanttAssignment("r")] });

        var days = ByResource(gantt.Snapshot, "r");
        var hours = new RowLayout(gantt.Snapshot, new RowOptions(["r"]) { ByResource = true, Hourly = true });

        Assert.Equal([("am", 0), ("pm", 1), ("m", 2)], days.LanesAt(0).Select(x => (gantt.Snapshot.Tasks[x.Row].Id, x.Lane)));
        Assert.Equal([("am", 0), ("pm", 0), ("m", 1)], hours.LanesAt(0).Select(x => (gantt.Snapshot.Tasks[x.Row].Id, x.Lane)));
    }

    [Fact]
    public void ACollapsedTeamHidesItsPeopleAndKeepsOneRow()
    {
        var layout = ByResource(Staffed().Snapshot, "t");

        Assert.Equal(["R:t:0", "R:solo:0", "U:0", "u:1"], Describe(layout));
        Assert.True(layout.Uniform);
        Assert.Empty(layout.LanesAt(0));
        Assert.Equal(0, layout.AnchorOf(layout.Snapshot.RowOf("b")));
    }

    [Fact]
    public void FilteredTasksLeaveTheResourceRowsAndAreCountedOnce()
    {
        var layout = new RowLayout(Staffed().Snapshot, new RowOptions(["p1"]) { ByResource = true, Filtered = new HashSet<string>(["b"], StringComparer.Ordinal) });

        Assert.Equal(["R:t:0", "R:p1:1", "R:p2:1", "m:2", "R:solo:0", "U:0", "u:1"], Describe(layout));
        Assert.Equal([(1, 0)], layout.LanesAt(1));
        Assert.Equal(1, layout.FilteredCount);
    }

    [Fact]
    public void ADeepChainOfResourcesIsLaidOutWithoutRunningOutOfStack()
    {
        const int depth = 100_000;
        var task = new GanttTask { Id = "t", Name = "t", Start = S(Nov(2)), Finish = F(Nov(2)), Assignments = [new($"r{depth - 1}")] };
        var snapshot = new GanttSnapshot(1, [task], [], [.. Enumerable.Range(0, depth).Select(static i => new GanttResource { Id = $"r{i}", ParentId = i == 0 ? null : $"r{i - 1}" })], CalendarIndex.Default, null);

        var open = ByResource(snapshot);
        var closed = ByResource(snapshot, "r0");

        Assert.Equal((depth + 2, depth, $"t:{depth}"), (open.Count, open.AnchorOf(0), Describe(open)[depth]));
        Assert.Equal((2, 0), (closed.Count, closed.AnchorOf(0)));
    }

    [Fact]
    public void TheResourceViewShowsNamesLoadsAndTheOverallocatedNames()
    {
        var view = RenderView(Staffed());

        Assert.Equal(["Team", "Kim", "a", "b", "Lee", "b", "m", "Solo", "Unassigned Tasks", "u"], Names(view));
        Assert.Equal(["p1", "p2"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id='b']").Select(static x => x.GetAttribute("data-resource")));
        Assert.Equal(["Team", "Kim"], view.FindAll(".mussel-gantt-table .mussel-gantt-overallocated").Select(static x => x.QuerySelector(".mussel-gantt-text")!.TextContent));
        Assert.Equal(5, view.FindAll(".mussel-gantt-table .mussel-gantt-resource").Count);
        Assert.Equal(3, view.FindAll(".mussel-gantt-table [data-toggle-resource]").Count);
        Assert.Null(view.Find(".mussel-gantt").GetAttribute("data-tall"));

        var kim = Loads(view, 1);
        Assert.Equal(["100%", "100%", "200%", "200%", "200%", "100%"], kim.Select(static x => x.Text));
        Assert.Equal([false, false, true, true, true, false], kim.Select(static x => x.Over));
        Assert.Contains("Kim\n16h / 8h (200%)", kim[2].Title, StringComparison.Ordinal);
        Assert.Equal(["50%", "50%", "125%", "125%", "125%", "75%"], Loads(view, 0).Select(static x => x.Text));
        Assert.Equal(["50%", "50%", "50%", "50%"], Loads(view, 4).Select(static x => x.Text));
        Assert.Empty(Loads(view, 7));
        Assert.Empty(view.FindAll(".mussel-gantt-over-mark"));
        Assert.Equal(["a", "b", "b", "m", "u"], view.FindAll(".mussel-gantt-bars .mussel-gantt-task[data-id]").Select(static x => x.GetAttribute("data-id")));
    }

    [Fact]
    public void ACollapsedPersonRowStacksItsBarsAndMarksTheOverallocation()
    {
        var view = RenderView(Staffed(), static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));

        Assert.Equal("1:2", view.Find(".mussel-gantt").GetAttribute("data-tall"));
        Assert.Contains("top:28px;height:56px", Row(view, 1).GetAttribute("style"), StringComparison.Ordinal);
        Assert.StartsWith("top:84px", Row(view, 2).GetAttribute("style"), StringComparison.Ordinal);
        var stacked = view.FindAll(".mussel-gantt-bars .mussel-gantt-task[data-row='1']");
        Assert.Equal([("a", null, "translate(0,28)"), ("b", "1", "translate(0,56)")], stacked.Select(static x => (x.GetAttribute("data-id"), x.GetAttribute("data-lane"), x.GetAttribute("transform"))));
        Assert.Equal(3, view.FindAll(".mussel-gantt-over-mark").Count);
        Assert.Empty(Loads(view, 1));
    }

    [Fact]
    public async Task CopyingWritesTheTasksInLanesToo()
    {
        var controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
        var view = RenderView(Staffed(), static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a", "b", "m", "u"]).AsTask());

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Copy, null, null));

        var text = (string)controller.Invocations["writeClipboard"].Single().Arguments[0]!;
        Assert.Equal(["a", "b", "m", "u"], text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Select(static x => x.Split('\t')[0]));
    }

    [Fact]
    public async Task TogglingAResourceReportsTheCollapsedIdsAndSwitchingBackRestoresTheTasks()
    {
        IReadOnlyCollection<string>? reported = null;
        var view = RenderView(Staffed(), parameters => parameters.Add(static p => p.CollapsedResourceIdsChanged, ids => reported = ids));

        await view.InvokeAsync(() => view.Instance.OnToggleResourceAsync("t"));

        Assert.Equal(["t"], reported);
        Assert.Equal(["Team", "Solo", "Unassigned Tasks", "u"], Names(view));

        await view.InvokeAsync(() => view.Instance.OnToggleResourceAsync("missing"));

        Assert.Equal(["t"], reported);

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));

        Assert.Equal(["g", "a", "b", "m", "u"], view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id")));
        Assert.Empty(view.FindAll(".mussel-gantt-load"));
    }

    [Fact]
    public async Task TheResourceViewCommandSwitchesTheViewAndReportsTheMode()
    {
        var modes = new List<GanttViewMode>();
        var view = Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, Staffed()).Add(static p => p.Culture, English).Add(static p => p.ViewModeChanged, modes.Add));

        Assert.False(view.Instance.Commands[GanttCommands.ResourceView].IsChecked);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ResourceView, null, null));

        Assert.Equal([GanttViewMode.Resources], modes);
        Assert.True(view.Instance.Commands[GanttCommands.ResourceView].IsChecked);
        Assert.Equal("Team", Names(view)[0]);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ResourceView, null, null));

        Assert.Equal([GanttViewMode.Resources, GanttViewMode.Tasks], modes);
        Assert.Equal("g", view.Find(".mussel-gantt-table .mussel-gantt-row").GetAttribute("data-id"));
    }

    [Fact]
    public async Task ATaskInsideACollapsedResourceKeepsItsPlaceAtTheResourceRow()
    {
        var controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]).AsTask());

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));

        Assert.Equal("1 1", AnchorRows(view));

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources));

        Assert.Equal("1 1", AnchorRows(view));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ScrollToTask, null, null));

        Assert.Equal(1, (int)controller.Invocations["reveal"][^1].Arguments[1]!);

        await view.InvokeAsync(() => gantt.RenameTask("a", "a2"));

        Assert.Equal(1, (int)controller.Invocations["select"][^1].Arguments[5]!);
    }

    [Fact]
    public void TheUnassignedRowStaysWhenEveryTaskHasAResource()
    {
        var gantt = Staffed();
        gantt.Replace(gantt.Find("u")! with { Assignments = [new GanttAssignment("solo")] });
        var view = RenderView(gantt);

        Assert.Equal(["Team", "Kim", "a", "b", "Lee", "b", "m", "Solo", "u", "Unassigned Tasks"], Names(view));
    }

    [Fact]
    public void TheDropRowsAreTheOtherResourcesAndTheUnassignedRowWithoutTheAssignedOnes()
    {
        var view = RenderView(Staffed());

        Assert.Equal("1000111111", view.Instance.DropRows("a", 2, Stamp(view)).Marks);
        Assert.Equal("1000000111", view.Instance.DropRows("b", 3, Stamp(view)).Marks);
        Assert.Equal("1111111100", view.Instance.DropRows("u", 9, Stamp(view)).Marks);
        Assert.Equal(string.Empty, view.Instance.DropRows("a", 3, Stamp(view)).Marks);

        view.Render(static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));

        Assert.Equal("10111111", view.Instance.DropRows("a", 1, Stamp(view)).Marks);

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));

        Assert.Equal(string.Empty, view.Instance.DropRows("a", 2, Stamp(view)).Marks);
    }

    [Fact]
    public void TheDropRowsGiveTheCalendarOfEachRowWhereADropChangesTheCalendarOfTheTask()
    {
        var gantt = Staffed();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "monToWed", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Thursday }, new GanttCalendarWeekDay { Day = DayOfWeek.Friday }, new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }] }], GanttCalendar.Default.Id);
        gantt.Replace(gantt.Snapshot.FindResource("p2")! with { CalendarId = "monToWed" });
        gantt.Replace(gantt.Snapshot.FindResource("solo")! with { CalendarId = "monToWed" });
        var view = RenderView(gantt);
        var snapshot = gantt.Snapshot;

        var drops = view.Instance.DropRows("a", 2, Stamp(view));

        Assert.Equal("1000111111", drops.Marks);
        Assert.Equal([-1, -1, -1, -1, 0, 0, 0, 0, -1, -1], drops.Calendars);
        var definition = Assert.Single(drops.Definitions);
        var expected = MusselGanttView.CalendarOf(snapshot.WorkOf(snapshot.Find("a")! with { Assignments = [new GanttAssignment("p2")] }));
        Assert.Equal(ScriptJson.ToElement(expected).GetRawText(), ScriptJson.ToElement(definition).GetRawText());
        Assert.NotEqual(ScriptJson.ToElement(MusselGanttView.CalendarOf(snapshot.Work)).GetRawText(), ScriptJson.ToElement(definition).GetRawText());
    }

    [Fact]
    public async Task DroppingABarOnAnotherResourceReplacesOnlyTheGrabbedAssignmentAndKeepsItsUnits()
    {
        var gantt = Staffed();
        GanttTaskChangingEventArgs? changing = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskChanging, args => changing = args));

        var result = await Reassign(view, "b", Nov(4), 5, 7);

        Assert.True(result.Accepted);
        Assert.Equal("p1:100,solo:50", Assigned(gantt, "b"));
        Assert.Equal(GanttOperation.Move, changing!.Operation);
        Assert.Equal(GanttChangeParts.Assignments, changing.Changes.GetTaskChanges("b") & GanttChangeParts.Assignments);
        Assert.Equal(["Team", "Kim", "a", "b", "Lee", "m", "Solo", "b", "Unassigned Tasks", "u"], Names(view));
    }

    [Fact]
    public async Task TheUnassignedRowTakesTheGrabbedAssignmentAwayAndGivesTheFirstOne()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        await Reassign(view, "b", Nov(4), 3, 8);
        await Reassign(view, "u", Nov(2), 8, 1);

        Assert.Equal("p2:50", Assigned(gantt, "b"));
        Assert.Equal("p1:100", Assigned(gantt, "u"));
    }

    [Fact]
    public async Task ADropOnRowsThatChangedSinceTheDragStartedIsRefused()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);
        var stamp = Stamp(view);

        await Reassign(view, "b", Nov(4), 5, 8, stamp);
        var stale = await Reassign(view, "a", Nov(2), 2, 6, stamp);

        Assert.False(stale.Accepted);
        Assert.Equal("p1:100", Assigned(gantt, "a"));
        Assert.Equal(string.Empty, view.Instance.DropRows("a", 2, stamp).Marks);
    }

    [Fact]
    public async Task ADropThatArrivesAfterTheViewSwitchedToTheTasksIsRefusedWithoutMovingTheDates()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);
        var stamp = Stamp(view);

        view.Render(static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Tasks));
        var result = await Reassign(view, "a", Nov(3), 2, 7, stamp);

        Assert.Equal((false, "The schedule has changed. Try again."), (result.Accepted, result.Reason));
        Assert.Equal(Nov(2), DateOnly.FromDateTime(gantt.Find("a")!.Start));
        Assert.Equal("p1:100", Assigned(gantt, "a"));
    }

    [Fact]
    public async Task AResourceThatAlreadyHasTheTaskOnlyMovesTheDates()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        var result = await Reassign(view, "b", Nov(5), 3, 4);

        Assert.True(result.Accepted);
        Assert.Equal("p1:100,p2:50", Assigned(gantt, "b"));
        Assert.Equal(Nov(5), DateOnly.FromDateTime(gantt.Find("b")!.Start));
    }

    [Fact]
    public async Task MovingAndReassigningIsOneStepOfUndo()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        await Reassign(view, "a", Nov(3), 2, 7);

        Assert.Equal("solo:100", Assigned(gantt, "a"));
        Assert.Equal(Nov(3), DateOnly.FromDateTime(gantt.Find("a")!.Start));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Undo, null, null));

        Assert.Equal("p1:100", Assigned(gantt, "a"));
        Assert.Equal(Nov(2), DateOnly.FromDateTime(gantt.Find("a")!.Start));
    }

    [Fact]
    public async Task ATaskWithoutOtherPermissionCannotBeReassigned()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskPermissions, static _ => GanttTaskPermissions.Dates));

        Assert.Equal(string.Empty, view.Instance.DropRows("a", 2, Stamp(view)).Marks);

        var result = await Reassign(view, "a", Nov(2), 2, 7);

        Assert.False(result.Accepted);
        Assert.Equal("p1:100", Assigned(gantt, "a"));
    }

    [Fact]
    public void SeveralSelectedBarsMoveTogetherByTheirIds()
    {
        var view = RenderView(Staffed());

        var move = view.Instance.MoveTargets("b", new GanttSelection { TaskIds = ["a", "b"] });

        Assert.Equal((2, null), (move.Count, move.Reason));
        Assert.Equal(["a", "b"], move.Ids);
        Assert.Empty(move.Rows);
    }

    [Fact]
    public async Task TheTreeOrderAndDependencyCommandsAreOffAndTheOutlineCommandsFoldTheResources()
    {
        IReadOnlyCollection<string>? reported = null;
        var view = RenderView(Staffed(), parameters => parameters.Add(static p => p.CollapsedResourceIdsChanged, ids => reported = ids));
        await view.InvokeAsync(() => view.Instance.SelectAsync(["a", "b"]).AsTask());
        var commands = view.Instance.Commands;

        Assert.Equal(
            [false, false, false, false, false, false, false, true, true],
            new[] { GanttCommands.Indent, GanttCommands.Outdent, GanttCommands.MoveUp, GanttCommands.MoveDown, GanttCommands.InsertTask, GanttCommands.Link, GanttCommands.Unlink, GanttCommands.Delete, GanttCommands.Copy }.Select(x => commands[x].IsEnabled));
        Assert.False(commands[GanttCommands.ExpandAll].IsEnabled);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.CollapseAll, null, null));

        Assert.Equal(["p1", "p2", "t"], reported!.Order(StringComparer.Ordinal));
        Assert.Equal(["Team", "Solo", "Unassigned Tasks", "u"], Names(view));
        Assert.Empty(view.Instance.Selection.TaskIds);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ExpandToLevel, null, "2"));

        Assert.Equal(["p1", "p2"], reported!.Order(StringComparer.Ordinal));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ExpandAll, null, null));

        Assert.Empty(reported!);
    }

    [Fact]
    public async Task AStackedBarCanBeSelected()
    {
        var view = RenderView(Staffed(), static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));

        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]).AsTask());

        Assert.Equal(["a"], view.Instance.Selection.TaskIds);
        Assert.Equal("a", view.Instance.Selection.ActiveTaskId);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.SelectAll, null, null));

        Assert.Equal(["a", "b", "m", "u"], view.Instance.Selection.TaskIds);
    }

    [Fact]
    public async Task TheExportJudgesTheOverallocationOverTheExportedDays()
    {
        var controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "r", Name = "Ray" });
            gantt.Add(Task("a", Nov(2), Nov(3)) with { Assignments = [new GanttAssignment("r")] });
            gantt.Add(Task("b", Nov(2).AddMonths(9), Nov(3).AddMonths(9)) with { Assignments = [new GanttAssignment("r")] });
            gantt.Add(Task("c", Nov(2).AddMonths(9), Nov(3).AddMonths(9)) with { Assignments = [new GanttAssignment("r")] });
        }

        var view = RenderView(gantt);
        Task<GanttExportResult>? pending = null;

        Assert.Empty(view.FindAll(".mussel-gantt-table .mussel-gantt-overallocated"));

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        Assert.Equal(["Ray"], view.Find(".mussel-gantt-export svg").QuerySelectorAll(".mussel-gantt-export-over").Select(static x => x.TextContent));

        await view.InvokeAsync(() => export.SetResult("""{"id":1,"empty":true,"tooLarge":false}"""));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TheExportRangeTakesTheBarsOfCollapsedResources()
    {
        var controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
        var gantt = Staffed();
        gantt.Replace(gantt.Find("a")! with { Deadline = F(Nov(20)) });
        var view = RenderView(gantt);
        var widths = new List<string?>();
        for (var frame = 1; frame <= 2; frame++)
        {
            var id = frame;
            var export = controller.Setup<string>("exportGantt", x => ((JsonElement)x.Arguments[0]!).GetProperty("frame").GetInt32() == id);
            view.Render(parameters => parameters.Add(static p => p.CollapsedResourceIds, id == 2 ? ["p1"] : []));
            Task<GanttExportResult>? pending = null;
            await view.InvokeAsync(() =>
            {
                pending = view.Instance.ExportSvgAsync();
            });

            widths.Add(view.Find(".mussel-gantt-export svg svg.mussel-gantt-chart").GetAttribute("width"));
            await view.InvokeAsync(() => export.SetResult($$"""{"id":{{id}},"empty":true,"tooLarge":false}"""));
            await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        }

        Assert.Equal(widths[0], widths[1]);
    }

    [Fact]
    public async Task NoTaskIsAddedFromTheResourceView()
    {
        var gantt = Staffed();
        var view = RenderView(gantt);

        var added = await view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(Nov(9).DayNumber, Nov(10).DayNumber, false, 0, null));
        var pasted = await view.InvokeAsync(() => view.Instance.PasteCellsAsync(2, "Name", [["x"], ["y"], ["z"]], Stamp(view), added.Rejections, null));

        Assert.False(added.Accepted);
        Assert.True(pasted.Accepted);
        Assert.Equal(["x", "y", "m", "u"], gantt.Snapshot.Tasks.Where(static x => x.Id != "g").Select(static x => x.Name));
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public void StackedBarsKeepTheirBaselines()
    {
        var gantt = Staffed();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]).Add(static p => p.Baseline, gantt.Snapshot));

        Assert.Equal(["a", "b", "b", "m", "u"], view.FindAll(".mussel-gantt-baseline").Select(static x => x.GetAttribute("data-id")));
        Assert.Equal("translate(0,56)", view.FindAll(".mussel-gantt-baseline")[1].GetAttribute("transform"));
    }

    [Fact]
    public async Task TheExportDrawsTheTallRowsTheResourceNamesAndTheLastTask()
    {
        var controller = JSInterop.SetupModule(MusselGanttView.ModulePath).SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Staffed(), static parameters => parameters.Add(static p => p.CollapsedResourceIds, ["p1"]));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal("252", svg.QuerySelector("svg.mussel-gantt-chart")!.GetAttribute("height"));
        Assert.Equal(["Team", "Kim"], svg.QuerySelectorAll(".mussel-gantt-export-over").Select(static x => x.TextContent));
        Assert.Contains(svg.QuerySelectorAll(".mussel-gantt-export-text"), static x => x.TextContent == "u");
        Assert.Equal(3, svg.QuerySelectorAll(".mussel-gantt-export-mark").Length);

        await view.InvokeAsync(() => export.SetResult("""{"id":1,"empty":true,"tooLarge":false}"""));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private static Task<ScriptCommitResult> Reassign(IRenderedComponent<MusselGanttView> view, string id, DateOnly date, int from, int to, int? stamp = null) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Move, id, date.DayNumber, false, view.Instance.Gantt.Snapshot.Version, 0, new GanttSelection { TaskIds = [id] }, from, to, stamp ?? Stamp(view)));

    private static string AnchorRows(IRenderedComponent<MusselGanttView> view) => view.Find(".mussel-gantt").GetAttribute("data-anchor")!.Split(' ', 2)[1];

    private static string Assigned(Gantt gantt, string id) =>
        String.Join(",", gantt.Find(id)!.Assignments.Select(static x => String.Create(CultureInfo.InvariantCulture, $"{x.ResourceId}:{x.Units}")));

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

    private static RowLayout ByResource(GanttSnapshot snapshot, params string[] collapsed) => new(snapshot, new RowOptions(collapsed) { ByResource = true });

    private static string[] Describe(RowLayout layout) =>
    [
        .. Enumerable.Range(0, layout.Count).Select(i => layout[i] switch
        {
            RowLayout.TotalRow => $"T:{layout.LevelAt(i)}",
            RowLayout.UnassignedRow => $"U:{layout.LevelAt(i)}",
            RowLayout.ResourceRow => $"R:{layout.Snapshot.Resources[layout.ResourceAt(i)].Id}:{layout.LevelAt(i)}",
            var row => $"{layout.Snapshot.Tasks[row].Id}:{layout.LevelAt(i)}"
        })
    ];

    private static AngleSharp.Dom.IElement Row(IRenderedComponent<MusselGanttView> view, int index) =>
        view.Find($".mussel-gantt-table .mussel-gantt-row[aria-rowindex='{index + 2}']");

    private static string[] Names(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-table .mussel-gantt-row").Select(static x => x.QuerySelector("[data-col='Name'] .mussel-gantt-text")!.TextContent)];

    private static List<(string? Text, bool Over, string Title)> Loads(IRenderedComponent<MusselGanttView> view, int index)
    {
        var y = ((index * 28) + 3).ToString(CultureInfo.InvariantCulture);
        return
        [
            .. view.FindAll($".mussel-gantt-load[y='{y}']").Select(static x => (
                (x.NextElementSibling is { } next) && next.ClassList.Contains("mussel-gantt-load-text") ? next.TextContent : null,
                x.ClassList.Contains("mussel-gantt-load-over"),
                x.QuerySelector("title")!.TextContent))
        ];
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.DayWidth, 40);
            configure?.Invoke(parameters);
        });
}
