namespace MusselGantt;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using static MusselGantt.ViewTestData;

public sealed class BoundParameterTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public BoundParameterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheTableWidthFollowsTheAppEvenWhenItAnswersTheWidthItPassedBefore()
    {
        var view = Bind<double>(Sample(), nameof(MusselGanttView.TableWidth), 400d, static x => Math.Round(x / 20) * 20);

        await view.InvokeAsync(() => view.Instance.OnTableWidthAsync(512));
        Assert.Contains("--mussel-gantt-table-width:520px", Style(view), StringComparison.Ordinal);

        await view.InvokeAsync(() => view.Instance.OnTableWidthAsync(515));
        Assert.Contains("--mussel-gantt-table-width:520px", Style(view), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAppThatOnlyPassesOrOnlyListensToTheWidthKeepsTheWidthTheUserLeaves()
    {
        double? reported = null;
        var passed = Render<MusselGanttView>(static parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.Culture, English).Add(static p => p.TableWidth, 400));
        var listened = Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, Sample()).Add(static p => p.Culture, English).Add(static p => p.TableWidthChanged, x => reported = x));

        await passed.InvokeAsync(() => passed.Instance.OnTableWidthAsync(500));
        await listened.InvokeAsync(() => listened.Instance.OnTableWidthAsync(500));
        passed.Render(static parameters => parameters.Add(static p => p.TableWidth, 400));
        listened.Render(static parameters => parameters.Add(static p => p.Culture, English));

        Assert.Equal(500, reported);
        Assert.Contains("--mussel-gantt-table-width:500px", Style(passed), StringComparison.Ordinal);
        Assert.Contains("--mussel-gantt-table-width:500px", Style(listened), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResizingAndHidingColumnsTheAppKeepsLeaveItsColumns()
    {
        IReadOnlyList<GanttColumn> columns = [.. GanttColumn.Defaults];
        var view = Bind<IReadOnlyList<GanttColumn>>(Sample(), nameof(MusselGanttView.Columns), columns, _ => columns);

        await view.InvokeAsync(() => view.Instance.OnColumnWidthAsync("Name", 300));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.HideColumn, null, "Start"));

        Assert.Contains("--mussel-gantt-col-1:240px", Style(view), StringComparison.Ordinal);
        Assert.NotEmpty(view.FindAll(".mussel-gantt-colhead[data-col='Start']"));
    }

    [Fact]
    public async Task TheZoomGoesBackToTheWidthTheAppAnswersAndTheScriptGetsThatWidth()
    {
        var view = Bind<double>(Sample(), nameof(MusselGanttView.DayWidth), 24d, static _ => 24d);
        var origin = view.Instance.Axis.Origin.DayNumber;

        var applied = await view.InvokeAsync(() => view.Instance.OnZoomAsync(origin, 100, 0, 10));

        Assert.Equal(24, applied);
        Assert.Equal("24", view.Find(".mussel-gantt").GetAttribute("data-day-width"));
    }

    [Fact]
    public async Task ExpandingGroupsTheAppKeepsCollapsedLeavesThemCollapsed()
    {
        IReadOnlyCollection<string> collapsed = ["g"];
        var view = Bind<IReadOnlyCollection<string>>(Sample(), nameof(MusselGanttView.CollapsedIds), collapsed, _ => collapsed);

        await view.InvokeAsync(() => view.Instance.OnToggleAsync("g"));
        Assert.Equal(["g", "c"], ShownIds(view));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ExpandAll, null, null));
        Assert.Equal(["g", "c"], ShownIds(view));
    }

    [Fact]
    public async Task ExpandingAResourceTheAppKeepsCollapsedLeavesItCollapsed()
    {
        IReadOnlyCollection<string> collapsed = ["t"];
        var view = Bind<IReadOnlyCollection<string>>(Staffed(), nameof(MusselGanttView.CollapsedResourceIds), collapsed, _ => collapsed, (nameof(MusselGanttView.ViewMode), GanttViewMode.Resources));

        await view.InvokeAsync(() => view.Instance.OnToggleResourceAsync("t"));

        Assert.Equal(["Team", "Solo", "Unassigned Tasks", "u"], Names(view));
    }

    [Fact]
    public async Task TheViewModeFollowsTheAppWhetherItTakesOrRefusesTheSwitch()
    {
        var refused = Bind<GanttViewMode>(Staffed(), nameof(MusselGanttView.ViewMode), GanttViewMode.Tasks, static _ => GanttViewMode.Tasks);
        var taken = Bind<GanttViewMode>(Staffed(), nameof(MusselGanttView.ViewMode), GanttViewMode.Tasks, static x => x);

        await refused.InvokeAsync(() => refused.Instance.ExecuteFromScriptAsync(GanttCommands.ResourceView, null, null));
        await taken.InvokeAsync(() => taken.Instance.ExecuteFromScriptAsync(GanttCommands.ResourceView, null, null));

        Assert.False(refused.Instance.Commands[GanttCommands.ResourceView].IsChecked);
        Assert.Equal("g", refused.Find(".mussel-gantt-table .mussel-gantt-row").GetAttribute("data-id"));
        Assert.True(taken.Instance.Commands[GanttCommands.ResourceView].IsChecked);
        Assert.Equal("Team", Names(taken)[0]);
    }

    [Fact]
    public async Task ClearingAFilterTheAppKeepsLeavesItApplied()
    {
        Func<GanttTask, bool> filter = static x => x.Id is "a";
        var view = Bind<Func<GanttTask, bool>?>(Sample(), nameof(MusselGanttView.TaskFilter), filter, _ => filter);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ClearFilter, null, null));

        Assert.Equal(["g", "a"], ShownIds(view));
        Assert.True(view.Instance.Commands[GanttCommands.ClearFilter].IsEnabled);
    }

    [Fact]
    public async Task AScrollTheAppAnswersWithItsPositionScrollsBack()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var position = new GanttScrollPosition(At(Nov(2), 0), 0);
        var view = Bind<GanttScrollPosition>(Sample(), nameof(MusselGanttView.ScrollPosition), position, _ => position);
        var origin = view.Instance.Axis.Origin.DayNumber;

        await view.InvokeAsync(() => view.Instance.OnScrolledAsync(origin, 5.5, 56));

        var scroll = Assert.Single(controller.Invocations["scrollTo"]);
        Assert.Equal((view.Instance.Axis.X(position.Date), 0d), ((double)scroll.Arguments[0]!, (double)scroll.Arguments[1]!));
    }

    [Theory]
    [InlineData(nameof(MusselGanttView.ShowTaskPath), GanttCommands.TaskPath, false)]
    [InlineData(nameof(MusselGanttView.ShowCriticalPath), GanttCommands.CriticalPath, false)]
    [InlineData(nameof(MusselGanttView.ShowBaseline), GanttCommands.Baseline, true)]
    [InlineData(nameof(MusselGanttView.ShowChangePreview), GanttCommands.ChangePreview, false)]
    public async Task ASwitchTheAppRefusesLeavesTheCommandAsTheAppHasIt(string name, string command, bool shown)
    {
        var gantt = Sample();
        var view = Bind<bool>(gantt, name, shown, _ => shown, (nameof(MusselGanttView.Baseline), gantt.Snapshot));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(command, null, null));

        Assert.Equal(shown, view.Instance.Commands[command].IsChecked);
    }

    private IRenderedComponent<MusselGanttView> Bind<TArg>(Gantt gantt, string name, object? value, Func<TArg, object?> answer, params (string Name, object? Value)[] others) =>
        Render<BoundHost<TArg>>(parameters => parameters
                .Add(static p => p.Gantt, gantt)
                .Add(static p => p.Name, name)
                .Add(static p => p.Value, value)
                .Add(static p => p.Answer, answer)
                .Add(static p => p.Others, others))
            .FindComponent<MusselGanttView>();

    private static string Style(IRenderedComponent<MusselGanttView> view) => view.Find(".mussel-gantt").GetAttribute("style") ?? string.Empty;

    private static string?[] ShownIds(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-table .mussel-gantt-row[data-id]").Select(static x => x.GetAttribute("data-id"))];

    private static string[] Names(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-table .mussel-gantt-row").Select(static x => x.QuerySelector("[data-col='Name'] .mussel-gantt-text")!.TextContent)];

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

    public sealed class BoundHost<TArg> : ComponentBase
    {
        private object? bound;

        [Parameter]
        public Gantt Gantt { get; set; } = default!;

        [Parameter]
        public string Name { get; set; } = string.Empty;

        [Parameter]
        public object? Value { get; set; }

        [Parameter]
        public Func<TArg, object?> Answer { get; set; } = static x => x;

        [Parameter]
        public IReadOnlyList<(string Name, object? Value)> Others { get; set; } = [];

        protected override void OnInitialized() => bound = Value;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MusselGanttView>(0);
            builder.AddComponentParameter(1, nameof(MusselGanttView.Gantt), Gantt);
            builder.AddComponentParameter(2, nameof(MusselGanttView.Culture), English);
            builder.AddComponentParameter(3, Name, bound);
            builder.AddComponentParameter(4, Name + "Changed", EventCallback.Factory.Create<TArg>(this, x => bound = Answer(x)));
            foreach (var other in Others)
            {
                builder.AddComponentParameter(5, other.Name, other.Value);
            }

            builder.CloseComponent();
        }
    }
}
