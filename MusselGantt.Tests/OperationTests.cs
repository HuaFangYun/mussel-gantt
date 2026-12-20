namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class OperationTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public OperationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task MovingABarKeepsItsWorkingDaysAndPushesTheSuccessors()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        IReadOnlyList<string>? pushed = null;
        view.Render(parameters => parameters.Add(static p => p.TaskChanging, e => pushed = e.Changes.UpdatedTasks));

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(5).DayNumber, false, gantt.Snapshot.Version, 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((Nov(5), Nov(11)), DatesOf(gantt, "a"));
        Assert.Equal(Nov(12), DatesOf(gantt, "b").Start);
        Assert.Contains("b", pushed!);
        Assert.Equal("Tasks rescheduled: 2", result.Notice);
        Assert.Equal(gantt.Snapshot.Version, result.Version);
    }

    [Fact]
    public async Task CalendarDaysKeepTheLengthInDays()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(7).DayNumber, true, gantt.Snapshot.Version, 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((Nov(7), Nov(11)), DatesOf(gantt, "a"));
    }

    [Fact]
    public async Task TheEndsAndTheProgressChangeOnlyTheirOwnValue()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        Assert.True((await Run(view, x => x.CommitTaskAsync(GanttOperation.Finish, "a", Nov(9).DayNumber, false, gantt.Snapshot.Version, 0, null))).Accepted);
        Assert.True((await Run(view, x => x.CommitTaskAsync(GanttOperation.Start, "a", Nov(3).DayNumber, false, gantt.Snapshot.Version, 0, null))).Accepted);
        Assert.True((await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "a", 75, false, gantt.Snapshot.Version, 0, null))).Accepted);
        var finishBeforeStart = await Run(view, x => x.CommitTaskAsync(GanttOperation.Start, "a", Nov(20).DayNumber, false, gantt.Snapshot.Version, 0, null));

        Assert.Equal((Nov(3), Nov(9), 75), (DatesOf(gantt, "a").Start, DatesOf(gantt, "a").Finish, gantt.Find("a")!.Progress));
        Assert.False(finishBeforeStart.Accepted);
        Assert.Equal("The finish date is earlier than the start date.", finishBeforeStart.Reason);
    }

    [Fact]
    public async Task GroupsMoveWithTheirTasksButNeitherGroupsNorMilestonesResize()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var moved = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "g", Nov(3).DayNumber, false, gantt.Snapshot.Version, 0, null));
        var resized = await Run(view, x => x.CommitTaskAsync(GanttOperation.Finish, "g", Nov(20).DayNumber, false, gantt.Snapshot.Version, 0, null));
        var milestone = await Run(view, x => x.CommitTaskAsync(GanttOperation.Finish, "m", Nov(20).DayNumber, false, gantt.Snapshot.Version, resized.Rejections, null));

        Assert.True(moved.Accepted);
        Assert.Equal((Nov(3), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal("This task can't be changed.", resized.Reason);
        Assert.Equal("This task can't be changed.", milestone.Reason);
    }

    [Fact]
    public async Task TheBeforeEventCanRefuseAChange()
    {
        var gantt = Sample();
        var version = gantt.Snapshot.Version;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskChanging, static e =>
            {
                e.Cancel = true;
                e.Reason = "Locked";
            })
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(5).DayNumber, false, version, 0, null));
        var later = await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "c", 10, false, version, 0, null));

        Assert.False(result.Accepted);
        Assert.Equal("Locked", result.Reason);
        Assert.Equal((GanttOperation.Move, GanttReasonKind.App), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Equal(version, gantt.Snapshot.Version);
        Assert.False(later.Accepted);
        Assert.Null(later.Reason);
    }

    [Fact]
    public async Task AChangeMadeAfterTheDragStartedIsRefused()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;
        gantt.SetDates("a", S(Nov(3)), F(Nov(6)));

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(9).DayNumber, false, version, 0, null));
        var progress = await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "a", 90, false, version, result.Rejections, null));

        Assert.False(result.Accepted);
        Assert.Equal("The schedule has changed. Try again.", result.Reason);
        Assert.True(progress.Accepted);
    }

    [Fact]
    public async Task TheViewsOwnCommitsDoNotMakeTheNextOneStale()
    {
        var gantt = Sample();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;

        var first = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(3).DayNumber, false, version, 0, null));
        var second = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(4).DayNumber, false, version, 0, null));

        Assert.True(first.Accepted);
        Assert.True(second.Accepted);
        Assert.Equal(Nov(4), DatesOf(gantt, "a").Start);
    }

    [Fact]
    public async Task PermissionsAndReadOnlyStopTheOperations()
    {
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "a" ? GanttTaskPermissions.Progress : GanttTaskPermissions.All));

        var moved = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(9).DayNumber, false, gantt.Snapshot.Version, 0, null));
        var progress = await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "a", 90, false, gantt.Snapshot.Version, moved.Rejections, null));
        var group = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "g", Nov(9).DayNumber, false, gantt.Snapshot.Version, moved.Rejections, null));
        var limited = view.Find(".mussel-gantt-task[data-id='a']").GetAttribute("data-perm");
        view.Render(parameters => parameters.Add(static p => p.ReadOnly, true));
        var readOnly = await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "c", 90, false, gantt.Snapshot.Version, group.Rejections, null));

        Assert.Equal("This task can't be changed.", moved.Reason);
        Assert.True(progress.Accepted);
        Assert.False(group.Accepted);
        Assert.False(readOnly.Accepted);
        Assert.Equal("2", limited);
        Assert.Equal("0", view.Find(".mussel-gantt-task[data-id='c']").GetAttribute("data-perm"));
    }

    [Fact]
    public async Task ConnectingFollowsTheDependencyRules()
    {
        var gantt = Sample();
        GanttDependency? connected = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Connected, e => connected = e.Dependency));

        var cycle = await Run(view, x => x.CommitConnectAsync("m", "a", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, 0, null));
        var family = await Run(view, x => x.CommitConnectAsync("g", "a", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, cycle.Rejections, null));
        var allowed = await Run(view, x => x.CommitConnectAsync("a", "c", GanttDependencyType.StartToStart, gantt.Snapshot.Version, family.Rejections, null));

        Assert.Equal("This would create a circular dependency.", cycle.Reason);
        Assert.Equal("Task 2 is this task, a parent task, or a subtask.", family.Reason);
        Assert.True(allowed.Accepted);
        Assert.Equal(GanttDependencyType.StartToStart, gantt.Snapshot.FindDependency("a", "c")!.Type);
        Assert.Equal("c", connected!.SuccessorId);
    }

    [Fact]
    public async Task ReconnectingMovesOneEnd()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await Run(view, x => x.CommitReconnectAsync(new GanttDependencyKey("a", "b"), false, "c", GanttDependencyType.FinishToFinish, gantt.Snapshot.Version, 0, null));
        var unchanged = await Run(view, x => x.CommitReconnectAsync(new GanttDependencyKey("b", "m"), true, "m", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, result.Rejections, null));

        Assert.True(result.Accepted);
        Assert.Null(gantt.Snapshot.FindDependency("a", "b"));
        Assert.Equal(GanttDependencyType.FinishToFinish, gantt.Snapshot.FindDependency("a", "c")!.Type);
        Assert.False(unchanged.Accepted);
    }

    [Fact]
    public async Task TheDependencyWindowReadsTheLagLikeThePredecessorColumn()
    {
        var gantt = Sample();
        var view = RenderView(gantt);

        var result = await Run(view, x => x.CommitDependencyAsync(new GanttDependencyKey("a", "b"), GanttDependencyType.StartToStart, " +2ed ", 0, null));
        var unreadable = await Run(view, x => x.CommitDependencyAsync(new GanttDependencyKey("a", "b"), GanttDependencyType.StartToStart, "two", result.Rejections, null));

        Assert.True(result.Accepted);
        Assert.Equal(new GanttLag(2, GanttLagUnit.CalendarDays), gantt.Snapshot.FindDependency("a", "b")!.Lag);
        Assert.Equal("The value 'two' can't be read.", unreadable.Reason);
    }

    [Fact]
    public async Task AddingFromTheEmptyRowSnapsToWorkingDaysAndSelectsTheName()
    {
        var gantt = Sample();
        GanttTask? added = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskAdded, e => added = e.Task));

        var result = await Run(view, x => x.CommitAddTaskAsync(Nov(14).DayNumber, Nov(18).DayNumber, false, 0, null));

        var task = gantt.Find(result.Id!)!;
        Assert.Equal((Nov(16), Nov(18), string.Empty, GanttTaskMode.Auto), (DaysOf(gantt, task).Start, DaysOf(gantt, task).Finish, task.Name, task.Mode));
        Assert.Equal(task.Id, added!.Id);
        Assert.Equal((task.Id, "Name"), (view.Instance.Selection.ActiveTaskId, view.Instance.Selection.ActiveColumnId));
    }

    [Fact]
    public async Task AddingFromTheEmptyRowFollowsTheParentOfTheLastShownRow()
    {
        var gantt = Create([Task("x", Nov(2), Nov(3)), Task("g", Nov(4), Nov(4)), Task("a", Nov(4), Nov(5), "g")]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.CollapsedIds, ["g"]));

        var result = await Run(view, x => x.CommitAddTaskAsync(Nov(16).DayNumber, Nov(18).DayNumber, false, 0, null));

        Assert.Null(gantt.Find(result.Id!)!.ParentId);
    }

    [Fact]
    public async Task UnconnectableTargetsCarryTheirReasonAndNumber()
    {
        var gantt = Sample();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "c" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var targets = await view.InvokeAsync(() => view.Instance.UnconnectableTargets("m", true, null));

        Assert.Equal("cycle", targets.Targets["a"]);
        Assert.Equal("selfOrFamily", targets.Targets["g"]);
        Assert.Equal("1", targets.Numbers["g"]);
        Assert.Equal("notAllowed", targets.Targets["c"]);
    }

    private static Task<ScriptCommitResult> Run(IRenderedComponent<MusselGanttView> view, Func<MusselGanttView, Task<ScriptCommitResult>> action) =>
        view.InvokeAsync(() => action(view.Instance));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
