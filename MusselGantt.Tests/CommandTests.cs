namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CommandTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public CommandTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void EveryCommandHasADisplayNameInBothLanguages()
    {
        var view = RenderView(Sample());

        foreach (var command in view.Instance.Commands.All)
        {
            Assert.True(GanttTexts.English.Commands.ContainsKey(command.Name), command.Name);
            Assert.True(MusselGantt.Languages.Japanese.JapaneseTexts.Default.Commands.ContainsKey(command.Name), command.Name);
        }

        Assert.Equal("Indent", view.Instance.Commands[GanttCommands.Indent].DisplayName);
    }

    [Fact]
    public void ShiftArrowsIndentAndTheFinishNudgesHaveNoKeys()
    {
        var commands = RenderView(Sample()).Instance.Commands;

        Assert.Equal(["Alt+Shift+ArrowRight"], commands[GanttCommands.Indent].Keys);
        Assert.Equal(["Alt+Shift+ArrowLeft"], commands[GanttCommands.Outdent].Keys);
        Assert.Empty(commands[GanttCommands.EndEarlier].Keys);
        Assert.Empty(commands[GanttCommands.EndLater].Keys);
        Assert.Equal(["Alt+ArrowRight"], commands[GanttCommands.MoveLater].Keys);
    }

    [Fact]
    public async Task IndentOutdentAndMovesFollowTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "a");
        Assert.False(view.Instance.Commands[GanttCommands.Indent].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.MoveUp].IsEnabled);
        await Select(view, "b");
        Assert.False(view.Instance.Commands[GanttCommands.Indent].IsEnabled);
        await Select(view, "c");
        await Execute(view, GanttCommands.Indent);
        Assert.Equal("g", gantt.Find("c")!.ParentId);
        await Execute(view, GanttCommands.Outdent);
        Assert.Null(gantt.Find("c")!.ParentId);
        await Select(view, "b");
        await Execute(view, GanttCommands.MoveUp);
        Assert.Equal(["b", "a", "m"], gantt.Snapshot.GetChildren("g").Select(static x => x.Id));
    }

    [Fact]
    public async Task OutdentTakesTheSiblingsBelowOrMovesNothing()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Milestone("m", Nov(2), "g"),
                Task("a", Nov(2), Nov(2), "g"),
                Task("b", Nov(4), Nov(4), "g"),
                Task("x", Nov(3), Nov(3))
            ],
            [Link("a", "x"), Link("x", "b")]);
        var view = RenderView(gantt);

        await Select(view, "m");
        Assert.False(view.Instance.Commands[GanttCommands.Outdent].IsEnabled);
        await Select(view, "a");
        await Execute(view, GanttCommands.Outdent);
        Assert.Equal(["m", "a", "b"], gantt.Snapshot.GetChildren("g").Select(static x => x.Id));
        Assert.False(gantt.CanUndo);

        gantt.Disconnect("x", "b");
        await Execute(view, GanttCommands.Outdent);
        Assert.Equal(["g", "a", "x"], gantt.Snapshot.TopLevel.Select(static x => x.Id));
        Assert.Equal(["b"], gantt.Snapshot.GetChildren("a").Select(static x => x.Id));
    }

    [Fact]
    public async Task LinkJoinsTheTasksInTableOrderAndUnlinkClearsOneTask()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "c", "a");
        await Execute(view, GanttCommands.Link);
        Assert.NotNull(gantt.Snapshot.FindDependency("a", "c"));
        await Select(view, "b");
        await Execute(view, GanttCommands.Unlink);
        Assert.Null(gantt.Snapshot.FindDependency("a", "b"));
        Assert.Null(gantt.Snapshot.FindDependency("b", "m"));
        Assert.NotNull(gantt.Snapshot.FindDependency("a", "c"));
    }

    [Fact]
    public async Task InsertAddsAnAutoTaskBeforeTheActiveRow()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "b");
        await Execute(view, GanttCommands.InsertTask);

        var children = gantt.Snapshot.GetChildren("g");
        var inserted = children[1];
        Assert.Equal(["a", inserted.Id, "b", "m"], children.Select(static x => x.Id));
        Assert.Equal((Nov(2), Nov(2), GanttTaskMode.Auto), (DaysOf(gantt, inserted).Start, DaysOf(gantt, inserted).Finish, inserted.Mode));
        Assert.Equal((inserted.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));
    }

    [Fact]
    public async Task DeleteRaisesTheEventsAndUndoBringsTheTasksBack()
    {
        var gantt = Sample();
        GanttDeletingEventArgs? deleting = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Deleting, e => deleting = e));

        await Select(view, "g");
        await Execute(view, GanttCommands.Delete);
        Assert.Equal(["c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(["g"], deleting!.TaskIds);
        Assert.Contains("a", deleting.Changes.DeletedTasks);
        await Execute(view, GanttCommands.Undo);
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.Contains("g", view.Instance.Selection.TaskIds);
        await Execute(view, GanttCommands.Redo);
        Assert.Single(gantt.Snapshot.Tasks);
    }

    [Fact]
    public async Task DeletingASelectedDependencyKeepsTheTasks()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await view.InvokeAsync(() => view.Instance.SelectAsync([], [new GanttDependencyKey("a", "b")]).AsTask());
        await Execute(view, GanttCommands.Delete);

        Assert.Null(gantt.Snapshot.FindDependency("a", "b"));
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public async Task NudgesMoveByOneWorkingDay()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        await Select(view, "c");
        await Execute(view, GanttCommands.MoveLater);
        Assert.Equal((Nov(12), Nov(16)), DatesOf(gantt, "c"));
        await Execute(view, GanttCommands.EndEarlier);
        Assert.Equal((Nov(12), Nov(13)), DatesOf(gantt, "c"));
        await Select(view, "g");
        Assert.False(view.Instance.Commands[GanttCommands.EndLater].IsEnabled);
    }

    [Fact]
    public async Task CopyAndPasteAddsTheTreeWithNewIds()
    {
        var gantt = Sample();
        GanttPastingEventArgs? pasting = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Pasting, e => pasting = e));

        await Select(view, "g");
        Assert.False(view.Instance.Commands[GanttCommands.Paste].IsEnabled);
        await Execute(view, GanttCommands.Copy);
        await Select(view, "c");
        await Execute(view, GanttCommands.Paste);

        var top = gantt.Snapshot.TopLevel;
        Assert.Equal(3, top.Length);
        var copy = top[1];
        Assert.NotEqual("g", copy.Id);
        Assert.Equal(["a", "b", "m"], gantt.Snapshot.GetChildren(copy.Id).Select(static x => x.Name));
        var copied = gantt.Snapshot.GetChildren(copy.Id);
        Assert.NotNull(gantt.Snapshot.FindDependency(copied[0].Id, copied[1].Id));
        Assert.Equal(4, pasting!.Tasks.Count);
        Assert.Equal(4, view.Instance.Selection.TaskIds.Count);
    }

    [Fact]
    public async Task GroupsOpenAndCloseFromTheCommands()
    {
        var gantt = Sample();
        IReadOnlyCollection<string>? collapsed = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedIdsChanged, ids => collapsed = ids));

        await Select(view, "g", "a");
        await Execute(view, GanttCommands.Collapse);
        Assert.Equal(["g"], collapsed!);
        Assert.Equal(["g"], view.Instance.Selection.TaskIds);
        await Execute(view, GanttCommands.ExpandAll);
        Assert.Empty(collapsed!);
        await Execute(view, GanttCommands.ExpandToLevel, "1");
        Assert.Equal(["g"], collapsed!);
    }

    [Fact]
    public async Task TaskInformationNeedsTheAppToRunIt()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        string? opened = null;

        await Select(view, "a");
        Assert.False(view.Instance.Commands[GanttCommands.TaskInformation].IsEnabled);
        await view.InvokeAsync(() => view.Instance.Commands.SetExecute(GanttCommands.TaskInformation, context =>
        {
            opened = context.Selection.TaskIds[0];
            return System.Threading.Tasks.Task.CompletedTask;
        }));
        await view.InvokeAsync(() => view.Instance.Commands.SetCanExecute(GanttCommands.TaskInformation, static _ => true));
        await Execute(view, GanttCommands.TaskInformation);

        Assert.Equal("a", opened);
    }

    [Fact]
    public async Task MenusListTheCommandsAndTheColumns()
    {
        var gantt = new Gantt { Options = new MusselGanttOptions() };
        gantt.Options.Menu.Hidden.Add(GanttCommands.Cut);
        gantt.Options.Menu.Items.Add(new GanttMenuItem { Name = "Note", Text = "Add note" });
        gantt.Add(Task("a", Nov(2), Nov(3)));
        string? clicked = null;
        IReadOnlyList<GanttColumn>? changed = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.MenuItemClicked, e => clicked = e.Name)
            .Add(static p => p.ColumnsChanged, columns => changed = columns));
        var selection = new GanttSelection { TaskIds = ["a"], ActiveTaskId = "a", ActiveColumnId = "Start" };

        var cell = await view.InvokeAsync(() => view.Instance.MenuAsync("cell", "Start", selection));
        var column = await view.InvokeAsync(() => view.Instance.MenuAsync("column", "Number", null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.HideColumn, "Start", null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync("Note", null, null));

        string[] names = [.. cell.Where(static x => x.Name.Length > 0).Select(static x => x.Name)];
        Assert.DoesNotContain(GanttCommands.Cut, names);
        Assert.Equal("Note", names[^1]);
        Assert.Contains(cell, static x => (x.Name == GanttCommands.ShowColumn) && (x.Label == "Show Notes") && (x.Argument == "Notes"));
        Assert.Contains(cell, static x => (x.Name == GanttCommands.HideColumn) && x.Enabled && (x.Argument == "Start"));
        Assert.Equal("Alt+Shift+→", cell.Single(static x => x.Name == GanttCommands.Indent).Key);
        Assert.False(column.Single(static x => x.Name == GanttCommands.HideColumn).Enabled);
        Assert.DoesNotContain(column, static x => x.Name == GanttCommands.Copy);
        Assert.False(changed!.Single(static x => x.Kind == GanttColumnKind.Start).Visible);
        Assert.Equal("Note", clicked);
    }

    [Fact]
    public async Task HiddenAndDeletedTasksLeaveTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Select(view, "a", "c");
        Assert.Equal(["c"], view.Instance.Selection.TaskIds);
        await view.InvokeAsync(() => gantt.Delete(["c"]));
        await view.WaitForAssertionAsync(() => Assert.Empty(view.Instance.Selection.TaskIds));
    }

    [Fact]
    public async Task SelectionChangesAreReportedOnceAfterAShortWait()
    {
        var gantt = Sample();
        var reported = new List<GanttSelection>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.SelectionChanged, reported.Add));

        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["a"] }));
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["b"] }));

        for (var i = 0; (i < 100) && (reported.Count == 0); i++)
        {
            await System.Threading.Tasks.Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        await System.Threading.Tasks.Task.Delay(100, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(reported);
        Assert.Equal(["b"], reported[0].TaskIds);
    }

    [Fact]
    public async Task ReadOnlyKeepsOnlyTheCommandsThatDoNotEdit()
    {
        var gantt = Sample();
        gantt.SetProgress("a", 50);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ReadOnly, true));

        await Select(view, "g");
        var commands = view.Instance.Commands;
        Assert.False(commands[GanttCommands.Undo].IsEnabled);
        Assert.False(commands[GanttCommands.Delete].IsEnabled);
        Assert.False(commands[GanttCommands.MoveLater].IsEnabled);
        Assert.True(commands[GanttCommands.Copy].IsEnabled);
        Assert.True(commands[GanttCommands.Collapse].IsEnabled);
        Assert.True(commands[GanttCommands.SelectAll].IsEnabled);
    }

    [Fact]
    public async Task RowsTakenOutOfAShiftRangeStayOutOfTheSelection()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        using var json = JsonDocument.Parse("""{"tasks":[],"links":[],"from":1,"to":4,"excluded":["b"],"rows":true}""");

        var selection = view.Instance.SelectionOf(json.RootElement)!;
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Delete, selection, null));

        Assert.Equal(["a", "m", "c"], selection.TaskIds);
        Assert.Equal(["g", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public async Task CommandsOnRowsChosenBeforeTheRowsChangedAreRefusedAndChangeNoOtherTask()
    {
        var gantt = Sample();
        var rejected = new List<GanttCommitRejectedEventArgs>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, rejected.Add));
        var bridge = new GanttScriptBridge(view.Instance);
        using var stale = JsonDocument.Parse($$"""{"tasks":[],"links":[],"from":1,"to":2,"rows":true,"stamp":{{Stamp(view)}},"excluded":[]}""");
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var selection = view.Instance.SelectionOf(stale.RootElement)!;
        await view.InvokeAsync(() => bridge.ExecuteCommandAsync(GanttCommands.Delete, null, stale.RootElement));
        await view.InvokeAsync(() => bridge.MenuItemAsync(GanttCommands.Delete, null, stale.RootElement));

        Assert.Empty(selection.TaskIds);
        Assert.Equal(["g", "a", "b", "m", "c"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([(GanttOperation.Command, GanttReasonKind.Changed), (GanttOperation.Command, GanttReasonKind.Changed)], rejected.Select(static x => (x.Operation, x.Reason.Kind)));
        Assert.Equal("The schedule has changed. Try again.", rejected[0].Reason.Message);
        using var current = JsonDocument.Parse($$"""{"tasks":[],"links":[],"from":1,"to":2,"rows":true,"stamp":{{Stamp(view)}},"excluded":[]}""");
        await view.InvokeAsync(() => bridge.ExecuteCommandAsync(GanttCommands.Delete, null, current.RootElement));
        Assert.Equal(["g", "a", "b", "m"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public async Task InsertingWithoutASelectionFollowsTheLastShownRow()
    {
        var gantt = CollapsedLastGroup();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Execute(view, GanttCommands.InsertTask);

        var task = gantt.Snapshot.Tasks[^1];
        Assert.Equal((string.Empty, Nov(4)), (task.Name, DaysOf(gantt, task).Start));
        Assert.Null(task.ParentId);
    }

    [Fact]
    public async Task PastingWithoutASelectionFollowsTheLastShownRow()
    {
        var gantt = CollapsedLastGroup();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        await Select(view, "x");
        await Execute(view, GanttCommands.Copy);
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Paste, GanttSelection.Empty, null));

        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
        Assert.Null(gantt.Snapshot.Tasks[^1].ParentId);
    }

    private static Gantt CollapsedLastGroup() =>
        Create([Task("x", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("a", Nov(4), Nov(5), "g"), Task("b", Nov(9), Nov(10), "g")]);

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids).AsTask());

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name, string? argument = null) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, argument));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
