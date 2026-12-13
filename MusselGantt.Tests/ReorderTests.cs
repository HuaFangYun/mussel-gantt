namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ReorderTests : BunitContext
{
    private const string Changed = "The schedule has changed. Try again.";

    private const string Cycle = "The dependency would make a cycle.";

    private const string NotAllowed = "This change is not allowed for the task.";

    private const string InsideG = "Task 2 is this task, one of its groups or one of its subtasks.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public ReorderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task DroppingBelowATaskPutsTheRowsAfterItUnderTheSameGroupAsOneStep()
    {
        var gantt = Tree();
        GanttTaskReorderingEventArgs? reordering = null;
        GanttTaskReorderedEventArgs? reordered = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskReordering, e => reordering = e)
            .Add(static p => p.TaskReordered, e => reordered = e));

        var result = await Reorder(view, "a", ["x"]);

        Assert.True(result.Accepted);
        Assert.Equal(["g", "h", "y"], Children(gantt, null));
        Assert.Equal(["a", "x", "b"], Children(gantt, "g"));
        Assert.Equal(["x"], reordering!.TaskIds);
        Assert.Equal(("g", "b"), (reordering.ParentId, reordering.BeforeId));
        Assert.Contains("x", reordering.Changes.UpdatedTasks);
        Assert.Equal(["x"], reordered!.TaskIds);
        Assert.Equal(("g", "b"), (reordered.ParentId, reordered.BeforeId));

        await Execute(view, GanttCommands.Undo);

        Assert.Equal(["x", "g", "h", "y"], Children(gantt, null));
        Assert.Equal(["a", "b"], Children(gantt, "g"));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public async Task DroppingBelowAnExpandedGroupPutsTheRowsFirstInItAndBelowACollapsedOneAfterIt()
    {
        var gantt = Tree();
        var view = RenderView(gantt);

        await Reorder(view, "g", ["y"]);

        Assert.Equal(["y", "a", "b"], Children(gantt, "g"));

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("h"));
        await Reorder(view, "h", ["x"]);

        Assert.Equal(["g", "h", "x"], Children(gantt, null));
    }

    [Fact]
    public async Task SeveralRowsMoveInTheirOrderWithTheirSubtasks()
    {
        var gantt = Tree();
        GanttTaskReorderedEventArgs? reordered = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskReordered, e => reordered = e));

        var targets = await Targets(view, "h", "x", "c", "a");
        await Reorder(view, "y", ["h", "x", "c", "a"]);

        Assert.Equal(3, targets.Count);
        Assert.Equal(["x", "a", "h"], reordered!.TaskIds);
        Assert.Equal(["g", "y", "x", "a", "h"], Children(gantt, null));
        Assert.Equal(["b"], Children(gantt, "g"));
        Assert.Equal(["c", "k"], Children(gantt, "h"));
    }

    [Fact]
    public async Task TheRowsGoBeforeTheFirstRowBelowTheLineThatStays()
    {
        var gantt = Tree();
        var view = RenderView(gantt);

        var result = await Reorder(view, "x", ["g", "y"]);

        Assert.True(result.Accepted);
        Assert.Equal(["x", "g", "y", "h"], Children(gantt, null));
    }

    [Fact]
    public async Task DroppingWhereTheRowsAlreadyAreChangesNothing()
    {
        var gantt = Tree();
        var raised = false;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskReordering, _ => raised = true));
        var version = gantt.Snapshot.Version;

        var below = await Reorder(view, "a", ["b"]);
        var self = await Reorder(view, "a", ["a"]);
        var top = await Reorder(view, null, ["x"]);
        var pair = await Reorder(view, "x", ["g", "h"]);

        Assert.Equal((true, true, true, true), (below.Accepted, self.Accepted, top.Accepted, pair.Accepted));
        Assert.False(raised);
        Assert.False(gantt.CanUndo);
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    [Fact]
    public async Task TheRowsThatCannotTakeTheMovedRowsCarryTheirReason()
    {
        var view = RenderView(Tree());
        var looped = RenderView(Tree(Link("x", "y")));
        var chained = RenderView(Create([Task("p", Nov(2), Nov(2)), Task("p1", Nov(2), Nov(3), "p"), Task("w", Nov(4), Nov(5)), Task("z", Nov(6), Nov(9))], [Link("p", "w"), Link("w", "z")]));

        var inside = await Targets(view, "g", "b");
        var linked = await Targets(view, "y");
        var startLinked = await Targets(RenderView(Create([Task("p", Nov(2), Nov(2)), Task("p1", Nov(2), Nov(3), "p"), Task("w", Nov(4), Nov(5))], [Link("p", "w", GanttDependencyType.StartToStart)])), "w");
        var preceded = await Targets(chained, "w");
        var reached = await Targets(looped, "x");
        var reaching = await Targets(chained, "z");
        var leftGroup = await Targets(RenderView(Tree(Link("g", "h"))), "b");
        var leftLink = await Targets(RenderView(Create([Task("q", Nov(2), Nov(2)), Task("q1", Nov(2), Nov(3), "q"), Task("p", Nov(4), Nov(4)), Task("p1", Nov(4), Nov(5), "p"), Task("p2", Nov(4), Nov(5), "p")], [Link("q", "p")])), "p2");

        Assert.Equal(1, inside.Count);
        Assert.Null(inside.Reason);
        Assert.Equal([new ScriptRefusal(1, 3, InsideG)], inside.Refused);
        Assert.Equal([new ScriptRefusal(4, 6, Cycle)], linked.Refused);
        Assert.Equal([new ScriptRefusal(0, 1, Cycle)], startLinked.Refused);
        Assert.Equal([new ScriptRefusal(0, 1, Cycle)], preceded.Refused);
        Assert.Equal([new ScriptRefusal(4, 6, Cycle)], reached.Refused);
        Assert.Equal([new ScriptRefusal(0, 1, Cycle)], reaching.Refused);
        Assert.Empty(leftGroup.Refused);
        Assert.Empty(leftLink.Refused);
    }

    [Fact]
    public async Task TheRefusedRowsAreCountedInTheShownRows()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.ShowTotalRow, true).Add(static p => p.CollapsedIds, ["g"]));

        var targets = await Targets(view, "y");

        Assert.Equal([new ScriptRefusal(3, 5, Cycle)], targets.Refused);
    }

    [Fact]
    public async Task ARefusedDropIsRefusedAgainWhenItIsCommitted()
    {
        var gantt = Tree();
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, e => rejected = e));
        var version = gantt.Snapshot.Version;

        var result = await Reorder(view, "c", ["y"]);

        Assert.False(result.Accepted);
        Assert.Equal(Cycle, result.Reason);
        Assert.Equal((GanttOperation.Reorder, GanttReasonKind.Cycle), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Equal(version, gantt.Snapshot.Version);
    }

    [Fact]
    public async Task ATaskThatDoesNotAllowOtherChangesNeitherMovesNorTakesRows()
    {
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id is "h" or "a" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var into = await Targets(view, "x");
        var family = await Targets(view, "g");
        var result = await Reorder(view, "y", ["g"]);

        Assert.Equal([new ScriptRefusal(4, 6, NotAllowed)], into.Refused);
        Assert.Equal(NotAllowed, family.Reason);
        Assert.Empty(family.Refused);
        Assert.Equal(NotAllowed, result.Reason);
    }

    [Fact]
    public async Task ReadOnlyAndAFilterRefuseEveryMove()
    {
        var readOnly = RenderView(Tree(), static parameters => parameters.Add(static p => p.ReadOnly, true));
        var filtered = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id is "x" or "y"));

        Assert.Equal(NotAllowed, (await Targets(readOnly, "x")).Reason);
        Assert.Equal(NotAllowed, (await Targets(filtered, "x")).Reason);
        Assert.Equal(NotAllowed, (await Reorder(filtered, "y", ["x"])).Reason);
    }

    [Fact]
    public async Task AChangeOfTheTreeAfterTheDragStartedIsRefusedButOtherChangesAreNot()
    {
        var gantt = Tree();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;

        var first = await Reorder(view, "a", ["x"], version);
        var second = await Reorder(view, "g", ["y"], version);
        await view.InvokeAsync(() => gantt.SetDates("c", S(Nov(16)), F(Nov(17))));
        var dates = await Reorder(view, "h", ["k"], version);
        var reordered = Children(gantt, "h");
        await view.InvokeAsync(() => gantt.Move("c", "h", "k"));
        var moved = await Reorder(view, "h", ["k"], version);
        var later = gantt.Snapshot.Version;
        await view.InvokeAsync(() => gantt.Add(Task("n", Nov(2), Nov(3))));
        var added = await Reorder(view, "h", ["c"], later, moved.Rejections);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));
        var hidden = await Reorder(view, "a", ["n"], null, added.Rejections);
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("h"));
        var gone = await Reorder(view, "g", ["c"], null, hidden.Rejections);

        Assert.Equal((true, true, true), (first.Accepted, second.Accepted, dates.Accepted));
        Assert.Equal(["k", "c"], reordered);
        Assert.Equal((Changed, Changed, Changed, Changed), (moved.Reason, added.Reason, hidden.Reason, gone.Reason));
        Assert.Equal(["c", "k"], Children(gantt, "h"));
    }

    [Fact]
    public async Task RowsChosenBeforeTheRowsChangedMoveNoOtherRow()
    {
        var gantt = Tree();
        var view = RenderView(gantt);
        var version = gantt.Snapshot.Version;
        using var stale = JsonDocument.Parse($$"""{"tasks":[],"links":[],"from":2,"to":3,"rows":true,"stamp":{{Stamp(view)}},"excluded":[]}""");
        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));

        var result = await view.InvokeAsync(() => view.Instance.CommitReorderAsync(null, version, 0, view.Instance.SelectionOf(stale.RootElement)));

        Assert.Equal((false, Changed), (result.Accepted, result.Reason));
        Assert.Equal(["x", "g", "h", "y"], Children(gantt, null));
        Assert.Equal(["c", "k"], Children(gantt, "h"));
    }

    [Fact]
    public async Task TheBeforeEventCanRefuseAMove()
    {
        var gantt = Tree();
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters
            .Add(static p => p.TaskReordering, static e =>
            {
                e.Cancel = true;
                e.Reason = "Locked";
            })
            .Add(static p => p.CommitRejected, e => rejected = e));

        var result = await Reorder(view, "a", ["x"]);

        Assert.False(result.Accepted);
        Assert.Equal("Locked", result.Reason);
        Assert.Equal((GanttOperation.Reorder, GanttReasonKind.App), (rejected!.Operation, rejected.Reason.Kind));
        Assert.Equal(["x", "g", "h", "y"], Children(gantt, null));
    }

    [Fact]
    public async Task TheSelectionIsSentBackWithTheRowOfTheActiveTaskAfterAMove()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Tree());

        await Reorder(view, "b", ["x", "y"]);

        var arguments = controller.Invocations["select"][^1].Arguments;
        Assert.Equal(["x", "y"], (IEnumerable<string>)arguments[0]!);
        Assert.Equal(("x", true, 3), ((string?)arguments[2], (bool)arguments[4]!, (int)arguments[5]!));
    }

    [Fact]
    public async Task TheMoveCursorShowsOnlyWhileTheSelectedRowsCanMove()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Tree(), static parameters => parameters.Add(static p => p.TaskPermissions, static t => t.Id == "c" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        await Select(view, "x");
        await view.InvokeAsync(() => view.Instance.OnSelectionAsync(new GanttSelection { TaskIds = ["x"], ActiveTaskId = "x", ActiveColumnId = "Name" }));
        await Select(view, "x");
        await Select(view, "h");
        await Select(view, "x");
        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, true));
        view.Render(static parameters => parameters.Add(static p => p.ReadOnly, false));
        view.Render(static parameters => parameters.Add(static p => p.TaskFilter, static x => x.Id == "x"));

        Assert.Equal([false, true, false, true, false, true, false, true, false], controller.Invocations["setMovable"].Select(static x => (bool)x.Arguments[0]!));
    }

    private static Gantt Tree(params GanttDependency[] extra) => Create(
        [
            Task("x", Nov(2), Nov(3)),
            Task("g", Nov(4), Nov(4)),
            Task("a", Nov(4), Nov(5), "g"),
            Task("b", Nov(6), Nov(9), "g"),
            Task("h", Nov(10), Nov(10)),
            Task("c", Nov(10), Nov(11), "h"),
            Task("k", Nov(12), Nov(13), "h"),
            Task("y", Nov(2), Nov(3))
        ],
        [Link("x", "a"), Link("a", "b"), Link("b", "k"), Link("c", "k"), Link("y", "h"), .. extra]);

    private static string[] Children(Gantt gantt, string? parentId) =>
        [.. (parentId is null ? gantt.Snapshot.TopLevel : gantt.Snapshot.GetChildren(parentId)).Select(static x => x.Id)];

    private static GanttSelection Rows(string[] ids) => new() { TaskIds = ids, ActiveTaskId = ids[0], WholeRows = true };

    private static Task<ScriptReorder> Targets(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.ReorderTargets(Rows(ids)));

    private static Task<ScriptCommitResult> Reorder(IRenderedComponent<MusselGanttView> view, string? aboveId, string[] ids, long? version = null, int seen = 0) =>
        view.InvokeAsync(() => view.Instance.CommitReorderAsync(aboveId, version ?? view.Instance.Gantt.Snapshot.Version, seen, Rows(ids)));

    private static Task Select(IRenderedComponent<MusselGanttView> view, params string[] ids) =>
        view.InvokeAsync(() => view.Instance.SelectAsync(ids).AsTask());

    private static Task Execute(IRenderedComponent<MusselGanttView> view, string name) =>
        view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(name, null, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
