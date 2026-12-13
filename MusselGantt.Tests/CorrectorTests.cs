namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CorrectorTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public CorrectorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheCorrectedTaskIsPushedShownToTheBeforeEventAndUndoneInOneStep()
    {
        var gantt = Sample();
        var start = gantt.Snapshot;
        var contexts = new List<GanttTaskCorrectionContext>();
        GanttChangedEventArgs? changing = null;
        var changed = 0;
        gantt.Changed += (_, _) => changed++;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, context =>
            {
                contexts.Add(context);
                return context.After with { Start = S(Nov(9)), Finish = F(Nov(13)) };
            })
            .Add(static p => p.TaskChanging, e => changing = e.Changes));

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Move, "a", Nov(4).DayNumber, false, start.Version, 0, null));

        var context = Assert.Single(contexts);
        Assert.True(result.Accepted);
        Assert.Equal((GanttOperation.Move, S(Nov(2)), S(Nov(4))), (context.Operation, context.Before!.Start, context.After.Start));
        Assert.Same(start, context.Snapshot);
        Assert.Equal((Nov(9), Nov(13)), DatesOf(gantt, "a"));
        Assert.Equal(Nov(16), DatesOf(gantt, "b").Start);
        Assert.Equal(S(Nov(9)), changing!.After.Find("a")!.Start);
        Assert.Equal(1, changed);
        gantt.Undo();
        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "a"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task EachTaskTheOperationChangesIsCorrectedButNotThePushedOnes()
    {
        var gantt = Sample();
        var calls = new List<(GanttOperation, string)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskCorrector, context =>
        {
            calls.Add((context.Operation, context.After.Id));
            return context.After;
        }));

        await Select(view, "g");
        await Execute(view, GanttCommands.MoveLater);
        await Select(view, "a");
        await Execute(view, GanttCommands.EndLater);
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Start, "c", Nov(10).DayNumber, false, gantt.Snapshot.Version, 0, null));
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Finish, "c", Nov(18).DayNumber, false, gantt.Snapshot.Version, 0, null));
        await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "c", 30, false, gantt.Snapshot.Version, 0, null));

        Assert.Equal([(GanttOperation.Move, "a"), (GanttOperation.Move, "b"), (GanttOperation.Move, "m")], calls[..3].Order());
        Assert.Equal(
            [
                (GanttOperation.Finish, "a"),
                (GanttOperation.Start, "c"),
                (GanttOperation.Finish, "c"),
                (GanttOperation.Progress, "c")
            ],
            calls[3..]);
        Assert.Equal((Nov(10), Nov(18), 30), (DatesOf(gantt, "c").Start, DatesOf(gantt, "c").Finish, gantt.Find("c")!.Progress));
    }

    [Fact]
    public async Task AGroupKeepsTheDatesAndTheProgressOfItsChildren()
    {
        var gantt = Sample();
        var group = gantt.Find("g")!;
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskCorrector, static context =>
            context.After with { Name = context.After.Name + "!", Start = S(Nov(20)), Finish = F(Nov(25)), Progress = 90 }));

        var result = await Commit(view, "g", "Name", "Phase");

        var corrected = gantt.Find("g")!;
        Assert.True(result.Accepted);
        Assert.Equal(("Phase!", group.Start, group.Finish, group.Progress), (corrected.Name, corrected.Start, corrected.Finish, corrected.Progress));
    }

    [Theory]
    [InlineData("finish", "The finish is before the start.")]
    [InlineData("parent", "This change is not allowed for the task.")]
    [InlineData("id", "This change is not allowed for the task.")]
    [InlineData("progress", "This change is not allowed for the task.")]
    public async Task ACorrectionAgainstTheRulesIsRefusedWithAReason(string correction, string reason)
    {
        var gantt = Sample();
        var version = gantt.Snapshot.Version;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, context => correction switch
            {
                "finish" => context.After with { Finish = F(Nov(1)) },
                "parent" => context.After with { ParentId = null },
                "id" => context.After with { Id = "c" },
                _ => context.After with { Progress = 150 }
            })
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Run(view, x => x.CommitTaskAsync(GanttOperation.Progress, "a", 60, false, version, 0, null));

        Assert.False(result.Accepted);
        Assert.Equal(reason, result.Reason);
        Assert.Equal(GanttOperation.Progress, rejected!.Operation);
        Assert.Equal(version, gantt.Snapshot.Version);
        Assert.Equal(40, gantt.Find("a")!.Progress);
    }

    [Fact]
    public async Task ACellCorrectionAgainstTheRulesIsRefusedWithItsReason()
    {
        var gantt = Sample();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.TaskCorrector, static context => context.After with { Finish = F(Nov(1)) }));

        var result = await Commit(view, "c", "Name", "x");

        Assert.False(result.Accepted);
        Assert.Equal("The finish is before the start.", result.Reason);
        Assert.Equal("c", gantt.Find("c")!.Name);
    }

    [Fact]
    public async Task NewTasksComeWithoutABeforeTask()
    {
        var gantt = Sample();
        var calls = new List<(GanttOperation, bool)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskCorrector, context =>
        {
            calls.Add((context.Operation, context.Before is null));
            return context.After with { Notes = "checked" };
        }));

        await Run(view, x => x.CommitAddTaskAsync(Nov(16).DayNumber, Nov(18).DayNumber, false, 0, null));
        await Commit(view, null, "Name", "Typed");
        await Select(view, "c");
        await Execute(view, GanttCommands.InsertTask);
        await Select(view, "g");
        await Execute(view, GanttCommands.Copy);
        await Execute(view, GanttCommands.Paste);

        Assert.Equal(
            [
                (GanttOperation.AddTask, true),
                (GanttOperation.Cell, true),
                (GanttOperation.Command, true),
                (GanttOperation.Paste, true),
                (GanttOperation.Paste, true),
                (GanttOperation.Paste, true),
                (GanttOperation.Paste, true)
            ],
            calls);
        Assert.Equal(7, gantt.Snapshot.Tasks.Count(static x => x.Notes == "checked"));
    }

    [Fact]
    public async Task ARefusedCorrectionOfAnInsertedTaskAddsNothing()
    {
        var gantt = Sample();
        var version = gantt.Snapshot.Version;
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskCorrector, static context => context.After with { ParentId = "c" })
            .Add(static p => p.CommitRejected, e => rejected = e));

        await Select(view, "c");
        await Execute(view, GanttCommands.InsertTask);

        Assert.Equal((GanttOperation.Command, GanttReasonKind.NotAllowed), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Equal(version, gantt.Snapshot.Version);
        Assert.Equal(5, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public async Task TypedPastedAndFilledCellsAreCorrectedButClearedCellsAreNot()
    {
        var gantt = Sample();
        var calls = new List<(GanttOperation, string)>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskCorrector, context =>
        {
            calls.Add((context.Operation, context.After.Id));
            return context.After with { Name = context.After.Name.Trim() };
        }));

        await Commit(view, "c", "Name", " Review ");
        var typed = gantt.Find("c")!.Name;
        await view.InvokeAsync(() => view.Instance.FillCellsAsync(1, 2, "Progress", "Progress", "60", Stamp(view), 0, null));
        await view.InvokeAsync(() => view.Instance.PasteCellsAsync(4, "Name", [[" Pasted "]], Stamp(view), 0, null));
        await view.InvokeAsync(() => view.Instance.ClearCellsAsync(2, 2, "Name", "Name", Stamp(view), 0, null));

        Assert.Equal([(GanttOperation.Cell, "c"), (GanttOperation.Cell, "a"), (GanttOperation.Cell, "b"), (GanttOperation.Cell, "c")], calls);
        Assert.Equal(("Review", "Pasted", string.Empty), (typed, gantt.Find("c")!.Name, gantt.Find("b")!.Name));
        Assert.Equal((60, 60), (gantt.Find("a")!.Progress, gantt.Find("b")!.Progress));
    }

    [Fact]
    public async Task ArrangingConnectingDeletingUndoingAndTheApiAreNotCorrected()
    {
        var gantt = Sample();
        var calls = 0;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskCorrector, context =>
        {
            calls++;
            return context.After;
        }));

        await Select(view, "c");
        await Execute(view, GanttCommands.Indent);
        Assert.Equal("g", gantt.Find("c")!.ParentId);
        await Execute(view, GanttCommands.SetManual);
        Assert.Equal(GanttTaskMode.Manual, gantt.Find("c")!.Mode);
        await Execute(view, GanttCommands.Reschedule);
        await Run(view, x => x.CommitConnectAsync("a", "c", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, 0, null));
        Assert.NotNull(gantt.Snapshot.FindDependency("a", "c"));
        await Execute(view, GanttCommands.Undo);
        await Select(view, "c");
        await Execute(view, GanttCommands.Delete);
        gantt.SetStart("a", S(Nov(3)));

        Assert.Equal(0, calls);
        Assert.Null(gantt.Find("c"));
        Assert.Equal(Nov(3), DatesOf(gantt, "a").Start);
    }

    private static Task<ScriptCommitResult> Run(IRenderedComponent<MusselGanttView> view, Func<MusselGanttView, Task<ScriptCommitResult>> action) =>
        view.InvokeAsync(() => action(view.Instance));

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string? id, string column, string text) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, 0, null));

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids).AsTask());

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>> configure) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure(parameters);
        });
}
