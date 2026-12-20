namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class BaselineViewTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly GanttColumnKind[] BaselineKinds = [GanttColumnKind.BaselineStart, GanttColumnKind.BaselineFinish, GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance, GanttColumnKind.Deadline];

    private readonly BunitJSModuleInterop module;

    public BaselineViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void WithoutABaselineNothingIsDrawn()
    {
        var (gantt, _) = Slipped();
        var view = RenderView(gantt);

        Assert.Empty(view.FindAll(".mussel-gantt-baselines, .mussel-gantt-baseline"));
        Assert.False(view.Instance.Commands[GanttCommands.Baseline].IsEnabled);
        Assert.DoesNotContain("Baseline", Tooltip(view, "a"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBaselineIsDrawnBehindTheLinksAndTheBars()
    {
        var (gantt, baseline) = Slipped();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Baseline, baseline).Add(static p => p.TaskClass, static t => t.Id == "a" ? "outsourced" : null));
        var axis = view.Instance.Axis;

        var layers = view.Find(".mussel-gantt-chart").Children.Select(static x => x.GetAttribute("class")).ToList();
        Assert.True(layers.IndexOf("mussel-gantt-baselines") < layers.IndexOf("mussel-gantt-links"));
        Assert.Equal(["g", "a", "b", "m", "c"], view.FindAll(".mussel-gantt-baseline").Select(static x => x.GetAttribute("data-id")));
        var a = BaselineOf(view, "a");
        Assert.Equal("mussel-gantt-baseline mussel-gantt-is-not-started outsourced", a.GetAttribute("class"));
        Assert.Equal("translate(0,28)", a.GetAttribute("transform"));
        var bar = a.QuerySelector("rect.mussel-gantt-baseline-bar")!;
        Assert.Equal((Svg.Number(axis.X(Nov(2))), "72"), (bar.GetAttribute("x"), bar.GetAttribute("width")));
        Assert.Equal((Svg.Number(axis.X(Nov(2))), "120"), (BaselineOf(view, "g").QuerySelector("rect")!.GetAttribute("x"), BaselineOf(view, "g").QuerySelector("rect")!.GetAttribute("width")));
        var m = BaselineOf(view, "m");
        Assert.Contains("mussel-gantt-over-mark", m.GetAttribute("class"), StringComparison.Ordinal);
        Assert.Equal($"translate({Svg.Number(axis.X(Nov(9)) + 12)},0) rotate(45)", m.QuerySelector("rect.mussel-gantt-baseline-diamond")!.GetAttribute("transform"));
        Assert.EndsWith("\nBaseline: Mon 11/2/2026 – Wed 11/4/2026 (finish variance +2d)", Tooltip(view, "a"), StringComparison.Ordinal);
        Assert.EndsWith("\nBaseline: Mon 11/9/2026 – Fri 11/13/2026 (finish variance -5d)", Tooltip(view, "c"), StringComparison.Ordinal);
        Assert.DoesNotContain("Baseline", Tooltip(view, "n"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheColumnsShowTheBaselineAndTheVariance()
    {
        var (gantt, baseline) = Slipped();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Baseline, baseline).Add(static p => p.ShowBaseline, false).Add(static p => p.Columns, Shown(BaselineKinds)));

        Assert.Equal(["Baseline Start", "Baseline Finish", "Start Variance", "Finish Variance", "Deadline"], BaselineKinds.Select(x => view.Find($".mussel-gantt-colhead[data-col='{x}']").TextContent.Trim()));
        Assert.Equal(["Mon 11/2/2026", "Wed 11/4/2026", "0d", "+2d"], Texts(view, "a", GanttColumnKind.BaselineStart, GanttColumnKind.BaselineFinish, GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance));
        Assert.Equal(["Thu 11/5/2026", "Fri 11/6/2026", "+2d", "+2d"], Texts(view, "b", GanttColumnKind.BaselineStart, GanttColumnKind.BaselineFinish, GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance));
        Assert.Equal(["0d", "+2d"], Texts(view, "g", GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance));
        Assert.Equal(["-3d", "-5d"], Texts(view, "c", GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance));
        Assert.Equal([string.Empty, string.Empty, string.Empty, string.Empty], Texts(view, "n", GanttColumnKind.BaselineStart, GanttColumnKind.BaselineFinish, GanttColumnKind.StartVariance, GanttColumnKind.FinishVariance));
        Assert.Equal("true", Cell(view, "a", GanttColumnKind.FinishVariance).GetAttribute("aria-readonly"));
        Assert.Contains("mussel-gantt-end", Cell(view, "a", GanttColumnKind.FinishVariance).ClassName, StringComparison.Ordinal);
        Assert.Equal("11/2/2026\t11/4/2026\t0d\t+2d\r\n", view.Instance.CopyCells(1, 1, "BaselineStart", "FinishVariance"));
        Assert.Empty(view.FindAll(".mussel-gantt-baselines"));
    }

    [Fact]
    public async Task TheCommandAndTheMenuShowAndHideTheBaseline()
    {
        var (gantt, baseline) = Slipped();
        var changes = new List<bool>();
        var plain = RenderView(gantt);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Baseline, baseline).Add(static p => p.ShowBaselineChanged, changes.Add));

        var without = await plain.InvokeAsync(() => plain.Instance.MenuAsync("task", null, null));
        var before = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));
        await view.InvokeAsync(() => view.Instance.OnMenuItemAsync(GanttCommands.Baseline, null, null));

        Assert.DoesNotContain(without, static x => x.Name == GanttCommands.Baseline);
        var item = before.Single(static x => x.Name == GanttCommands.Baseline);
        Assert.Equal(("Baseline", true), (item.Label, item.Checked));
        Assert.Equal(GanttCommands.CriticalPath, before[before.IndexOf(item) - 1].Name);
        Assert.DoesNotContain(before, static x => x.Name == GanttCommands.SaveBaseline);
        Assert.Equal([false], changes);
        Assert.Empty(view.FindAll(".mussel-gantt-baselines"));
        Assert.DoesNotContain("Baseline", Tooltip(view, "a"), StringComparison.Ordinal);

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Baseline, null, null));

        Assert.Equal([false, true], changes);
        Assert.NotEmpty(view.FindAll(".mussel-gantt-baseline"));
    }

    [Fact]
    public async Task SavingTheBaselineHandsTheCurrentVersionToTheApp()
    {
        var (gantt, _) = Slipped();
        var saved = new List<GanttSnapshot>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.BaselineSaved, saved.Add));
        var readOnly = RenderView(gantt, static parameters => parameters.Add(static p => p.ReadOnly, true));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.SaveBaseline, null, null));

        Assert.Same(gantt.Snapshot, Assert.Single(saved));
        Assert.Empty(view.Instance.Commands[GanttCommands.SaveBaseline].Keys);
        Assert.False(readOnly.Instance.Commands[GanttCommands.SaveBaseline].IsEnabled);
    }

    [Fact]
    public void DeadlinesAreMarkedAndMissedOnesTurnRed()
    {
        var view = RenderView(Deadlines());
        var axis = view.Instance.Axis;

        var a = view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a'] g.mussel-gantt-deadline");
        var x = Svg.Number(axis.XEnd(Nov(6)));
        Assert.Equal("mussel-gantt-deadline", a.GetAttribute("class"));
        Assert.Equal((x, x, "28"), (a.QuerySelector("line")!.GetAttribute("x1"), a.QuerySelector("line")!.GetAttribute("x2"), a.QuerySelector("line")!.GetAttribute("y2")));
        Assert.Equal($"M{Svg.Number(axis.XEnd(Nov(6)) - 4)} 0.5H{Svg.Number(axis.XEnd(Nov(6)) + 4)}L{x} 5.5z", a.QuerySelector("path.mussel-gantt-deadline-mark")!.GetAttribute("d"));
        Assert.Equal("mussel-gantt-deadline mussel-gantt-missed", view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='b'] g.mussel-gantt-deadline").GetAttribute("class"));
        Assert.Equal("mussel-gantt-deadline", view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a']").LastElementChild!.GetAttribute("class"));
        Assert.Empty(view.FindAll(".mussel-gantt-bars .mussel-gantt-task[data-id='c'] .mussel-gantt-deadline"));
        Assert.EndsWith("\nDeadline: Fri 11/6/2026", Tooltip(view, "a"), StringComparison.Ordinal);
        Assert.EndsWith("\nDeadline: Wed 11/4/2026 (missed by 2d)", Tooltip(view, "b"), StringComparison.Ordinal);
        Assert.EndsWith("\nDeadline: Fri 11/6/2026", Tooltip(view, "w"), StringComparison.Ordinal);
        Assert.EndsWith("\nDeadline: Tue 11/3/2026 (missed by 1d)", Tooltip(view, "g"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDeadlineColumnReadsWritesAndClearsDates()
    {
        var gantt = Deadlines();
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.Columns, Shown([GanttColumnKind.Deadline]))
            .Add(static p => p.TaskPermissions, static t => t.Id == "w" ? GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var a = Cell(view, "a", GanttColumnKind.Deadline);
        var b = Cell(view, "b", GanttColumnKind.Deadline);
        var c = Cell(view, "c", GanttColumnKind.Deadline);
        Assert.Equal(("Fri 11/6/2026", "11/6/2026", Nov(6).DayNumber.ToString(CultureInfo.InvariantCulture)), (a.TextContent, a.GetAttribute("data-edit"), a.GetAttribute("data-day")));
        Assert.False(a.HasAttribute("aria-invalid"));
        Assert.Equal(("true", "Wed 11/4/2026 (missed by 2d)"), (b.GetAttribute("aria-invalid"), b.GetAttribute("title")));
        Assert.Contains("mussel-gantt-issue", b.ClassName, StringComparison.Ordinal);
        Assert.Equal((string.Empty, Nov(13).DayNumber.ToString(CultureInfo.InvariantCulture)), (c.GetAttribute("data-edit"), c.GetAttribute("data-day")));
        Assert.False(Cell(view, "g", GanttColumnKind.Deadline).HasAttribute("aria-readonly"));
        Assert.True(Cell(view, "w", GanttColumnKind.Deadline).HasAttribute("aria-readonly"));

        var written = await Commit(view, "c", "Deadline", "11/20");
        var group = await Commit(view, "g", "Deadline", "11/5", written.Rejections);
        var refused = await Commit(view, "w", "Deadline", "11/9", group.Rejections);
        var unread = await Commit(view, "a", "Deadline", "soon", refused.Rejections);
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);
        var cleared = await Commit(view, "a", "Deadline", " ", unread.Rejections);

        Assert.Equal((true, true, false, false, true), (written.Accepted, group.Accepted, refused.Accepted, unread.Accepted, cleared.Accepted));
        Assert.Equal((F(Nov(20)), F(Nov(5)), F(Nov(6)), null), (gantt.Find("c")!.Deadline, gantt.Find("g")!.Deadline, gantt.Find("w")!.Deadline, gantt.Find("a")!.Deadline));
        Assert.Equal(GanttChangeParts.Deadline, events.Single().GetTaskChanges("a"));
        Assert.Equal("\r\n11/4/2026\r\n", view.Instance.CopyCells(0, 1, "Deadline", "Deadline"));

        await view.InvokeAsync(() => view.Instance.ClearCellsAsync(0, 4, "Deadline", "Deadline", Stamp(view), cleared.Rejections, null));

        Assert.Equal([null, null, F(Nov(6)), null, null, F(Nov(20))], gantt.Snapshot.Tasks.Select(static x => x.Deadline));
    }

    [Fact]
    public async Task TheExportDrawsTheBaselineTheDeadlinesAndTheirCells()
    {
        var (gantt, baseline) = Slipped();
        gantt.Replace(gantt.Find("b")! with { Deadline = F(Nov(6)) });
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.Baseline, baseline).Add(static p => p.Columns, Shown(BaselineKinds)));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync(new GanttSvgExportOptions { IncludeTable = true });
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Equal(5, svg.QuerySelectorAll(".mussel-gantt-baselines .mussel-gantt-baseline").Length);
        Assert.Single(svg.QuerySelectorAll(".mussel-gantt-task[data-id='b'] g.mussel-gantt-deadline.mussel-gantt-missed"));
        var texts = svg.QuerySelectorAll("text.mussel-gantt-export-text").Select(static x => x.TextContent).ToList();
        Assert.Contains("Thu 11/5/2026", texts);
        Assert.Contains("+2d", texts);
        Assert.Contains("-5d", texts);
        Assert.Contains("Fri 11/6/2026", texts);
        Assert.Single(svg.QuerySelectorAll("path.mussel-gantt-export-issue"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private static (Gantt Gantt, GanttSnapshot Baseline) Slipped()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(4), "g"),
                Task("b", Nov(5), Nov(6), "g"),
                new GanttTask { Id = "m", Name = "m", Kind = GanttTaskKind.Milestone, Start = F(Nov(9)), Finish = F(Nov(9)) },
                Task("c", Nov(9), Nov(13))
            ],
            [Link("a", "b"), Link("b", "m")]);
        var baseline = gantt.Snapshot;
        gantt.SetFinish("a", F(Nov(6)));
        gantt.SetDates("c", S(Nov(4)), F(Nov(6)));
        gantt.Add(Task("n", Nov(10), Nov(11)));
        return (gantt, baseline);
    }

    private static Gantt Deadlines() => Create(
        [
            Task("a", Nov(2), Nov(4)) with { Deadline = F(Nov(6)) },
            Task("b", Nov(2), Nov(6)) with { Deadline = F(Nov(4)) },
            Task("w", Nov(2), Nov(7)) with { Mode = GanttTaskMode.Manual, Deadline = F(Nov(6)) },
            Task("g", Nov(2), Nov(2)) with { Deadline = F(Nov(3)) },
            Task("g1", Nov(2), Nov(4), "g"),
            Task("c", Nov(9), Nov(13))
        ]);

    private static GanttColumn[] Shown(GanttColumnKind[] kinds) =>
        [.. GanttColumn.Defaults.Select(x => kinds.Contains(x.Kind) ? x with { Visible = true } : x)];

    private static AngleSharp.Dom.IElement BaselineOf(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-baselines .mussel-gantt-baseline[data-id='{id}']");

    private static string Tooltip(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] title").TextContent;

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<MusselGanttView> view, string id, GanttColumnKind kind) =>
        view.Find($".mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell[data-col='{kind}']");

    private static string[] Texts(IRenderedComponent<MusselGanttView> view, string id, params GanttColumnKind[] kinds) => [.. kinds.Select(x => Cell(view, id, x).TextContent)];

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });
}
