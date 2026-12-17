namespace MusselGantt;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

using static MusselGantt.ViewTestData;

public sealed class BindingViewTests : BunitContext
{
    private const string NotAllowed = "This change is not allowed for the task.";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public BindingViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task AReadOnlyListHidesTheEmptyRowAndTheCommandsThatAddOrRemoveTasks()
    {
        var gantt = new Gantt();
        var plan = new FixedPlan { Tasks = new ReadOnlyCollection<PlanTask>([Item(1, Nov(2), Nov(3)), Item(2, Nov(4), Nov(5))]) };
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End)));
        var writable = RenderView(Create([Task("1", Nov(2), Nov(3)), Task("2", Nov(4), Nov(5))]));
        var view = RenderView(gantt);

        await view.InvokeAsync(() => view.Instance.SelectAsync(["1"]).AsTask());

        Assert.Equal(Rows(writable) - 1, Rows(view));
        Assert.False(view.Instance.Commands[GanttCommands.InsertTask].IsEnabled);
        Assert.False(view.Instance.Commands[GanttCommands.Delete].IsEnabled);
        Assert.True(view.Instance.Commands[GanttCommands.Indent].IsEnabled || view.Instance.Commands[GanttCommands.MoveDown].IsEnabled);
    }

    [Fact]
    public async Task ACellOnTheEmptyRowOfAReadOnlyListIsRefused()
    {
        var gantt = new Gantt();
        var plan = new FixedPlan { Tasks = new ReadOnlyCollection<PlanTask>([Item(1, Nov(2), Nov(3))]) };
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End)));
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.CommitCellAsync(null, "Name", "New", gantt.Snapshot.Version, 0, null));

        Assert.Equal((false, NotAllowed), (result.Accepted, result.Reason));
        Assert.Single(gantt.Snapshot.Tasks);
    }

    [Fact]
    public async Task FillingBelowAReadOnlyListFillsItsRowsWithoutAddingTasks()
    {
        var gantt = new Gantt();
        var plan = new FixedPlan { Tasks = new ReadOnlyCollection<PlanTask>([Item(1, Nov(2), Nov(3)), Item(2, Nov(4), Nov(5))]) };
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End)));
        var added = -1;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Filling, e => added = e.AddedRowCount));

        var result = await view.InvokeAsync(() => view.Instance.FillAsync(0, 0, "Start", "Start", 3, false, Stamp(view), 0, null));

        Assert.True(result.Accepted);
        Assert.Equal((0, 2), (added, gantt.Snapshot.Tasks.Length));
        Assert.Equal(Nov(3), plan.Tasks[1].Begin);
    }

    [Fact]
    public async Task AReadOnlyListOfDependenciesRefusesNewLines()
    {
        var gantt = new Gantt();
        var plan = new LinkedPlan { Tasks = [Item(1, Nov(2), Nov(3)), Item(2, Nov(4), Nov(5)), Item(3, Nov(6), Nov(6))], Links = new ReadOnlyCollection<PlanLink>([new PlanLink { From = 2, To = 3 }]) };
        gantt.Bind(plan, static b => b
            .Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End))
            .Dependencies(static x => x.Links, static d => d.Predecessor(static x => x.From).Successor(static x => x.To)));
        var view = RenderView(gantt);
        await view.InvokeAsync(() => view.Instance.SelectAsync(["1", "2"]).AsTask());

        var result = await view.InvokeAsync(() => view.Instance.CommitConnectAsync("1", "2", GanttDependencyType.FinishToStart, gantt.Snapshot.Version, 0, null));

        Assert.Equal((false, NotAllowed), (result.Accepted, result.Reason));
        Assert.False(view.Instance.Commands[GanttCommands.Link].IsEnabled);
        Assert.True(view.Instance.Commands[GanttCommands.InsertTask].IsEnabled);
        Assert.Single(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public async Task ATaskAddedOnTheEmptyRowIsTheItemThatCreateMakes()
    {
        var gantt = new Gantt();
        var plan = new Plan { Tasks = [Item(1, Nov(2), Nov(3))] };
        var next = -1;
        gantt.Bind(plan, b => b.Tasks(static x => x.Tasks, t =>
        {
            t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End);
            t.Create = () => new PlanTask { Id = next--, Title = "made" };
        }));
        var view = RenderView(gantt);

        var result = await view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(Nov(9).DayNumber, Nov(10).DayNumber, false, 0, null));

        Assert.Equal((true, "-1"), (result.Accepted, result.Id));
        Assert.Equal((-1, string.Empty), (plan.Tasks[1].Id, plan.Tasks[1].Title));
        Assert.Equal("-1", view.Instance.Selection.ActiveTaskId);
    }

    [Fact]
    public async Task ANewItemWithoutAnIdRefusesTheTask()
    {
        var gantt = new Gantt();
        var plan = new Plan { Tasks = [Item(1, Nov(2), Nov(3))] };
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t =>
        {
            t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End);
            t.Create = static () => new PlanTask();
        }));
        GanttCommitRejectedEventArgs? rejected = null;
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, e => rejected = e));

        var result = await view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(Nov(9).DayNumber, Nov(10).DayNumber, false, 0, null));
        var cell = await view.InvokeAsync(() => view.Instance.CommitCellAsync(null, "Start", "11/9/2026", gantt.Snapshot.Version, result.Rejections, null));

        Assert.Equal((false, NotAllowed), (result.Accepted, result.Reason));
        Assert.Equal((false, NotAllowed), (cell.Accepted, cell.Reason));
        Assert.Equal(GanttReasonKind.NotAllowed, rejected!.Reason.Kind);
        Assert.Single(plan.Tasks);
    }

    [Fact]
    public async Task WhatTheAppChangesInItsItemsIsShownInTheView()
    {
        var gantt = new Gantt();
        var plan = new ObservedPlan { Tasks = [new ObservedTask { Id = 1, Title = "a", Begin = Nov(2), End = Nov(3) }] };
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End)));
        var view = RenderView(gantt);
        var rows = Rows(view);

        await view.InvokeAsync(() => plan.Tasks[0].Title = "renamed");
        await view.InvokeAsync(() => plan.Tasks.Add(new ObservedTask { Id = 2, Title = "b", Begin = Nov(4), End = Nov(5) }));

        await view.WaitForAssertionAsync(() => Assert.StartsWith("renamed", view.Find(".mussel-gantt-task[data-id='1'] title").TextContent, StringComparison.Ordinal));
        Assert.Equal(rows + 1, Rows(view));
        Assert.False(view.Instance.Commands[GanttCommands.Undo].IsEnabled);
    }

    private static PlanTask Item(int id, DateOnly begin, DateOnly end) =>
        new() { Id = id, Title = id.ToString(CultureInfo.InvariantCulture), Begin = begin, End = end };

    private static int Rows(IRenderedComponent<MusselGanttView> view) => view.FindAll(".mussel-gantt-table .mussel-gantt-row").Count;

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });

    private sealed class Plan
    {
        public List<PlanTask> Tasks { get; set; } = [];
    }

    private sealed class LinkedPlan
    {
        public List<PlanTask> Tasks { get; set; } = [];

        public required ReadOnlyCollection<PlanLink> Links { get; init; }
    }

    private sealed class PlanLink
    {
        public int From { get; set; }

        public int To { get; set; }
    }

    private sealed class FixedPlan
    {
        public required ReadOnlyCollection<PlanTask> Tasks { get; init; }
    }

    private sealed class ObservedPlan
    {
        public ObservableCollection<ObservedTask> Tasks { get; set; } = [];
    }

    private sealed class ObservedTask : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public int Id { get; set => Set(ref field, value); }

        public string Title { get; set => Set(ref field, value); } = string.Empty;

        public DateOnly Begin { get; set => Set(ref field, value); }

        public DateOnly End { get; set => Set(ref field, value); }

        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private sealed class PlanTask
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }
    }
}
