namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class LateTaskTests : BunitContext
{
    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public LateTaskTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void LateTasksAreHatchedFromTheirProgressToTheStatusDate()
    {
        var view = RenderView(Planned());
        var axis = view.Instance.Axis;

        var late = view.Find(".mussel-gantt-task[data-id='a'] rect.mussel-gantt-late");
        Assert.Equal(Svg.Number(axis.X(Nov(3))), late.GetAttribute("x"));
        Assert.Equal("48", late.GetAttribute("width"));
        var pattern = view.Find(".mussel-gantt-task[data-id='a'] pattern.mussel-gantt-hatch");
        Assert.Equal($"url(#{pattern.Id})", late.GetAttribute("fill"));
        Assert.Equal("rotate(45)", pattern.GetAttribute("patternTransform"));
        Assert.NotNull(view.Find(".mussel-gantt-task[data-id='g'] rect.mussel-gantt-late"));
        Assert.NotNull(view.Find(".mussel-gantt-task[data-id='m'] rect.mussel-gantt-diamond-late"));
        Assert.Equal("clip-path:inset(0 0% 0 50%)", view.Find(".mussel-gantt-task[data-id='one'] circle.mussel-gantt-late").GetAttribute("style"));
        Assert.Empty(view.FindAll(".mussel-gantt-task[data-id='b'] .mussel-gantt-late, .mussel-gantt-task[data-id='done'] .mussel-gantt-late, .mussel-gantt-task[data-id='early'] .mussel-gantt-late"));
        Assert.Empty(view.FindAll(".mussel-gantt-bars .mussel-gantt-task:not([data-id]) .mussel-gantt-late"));
    }

    [Fact]
    public void TheTableAndTheTooltipGiveTheReasonAndTheDays()
    {
        var view = RenderView(Planned());

        var cell = view.Find(".mussel-gantt-row[data-id='a'] .mussel-gantt-cell[data-col='Progress']");
        Assert.Contains("mussel-gantt-late", cell.ClassName, StringComparison.Ordinal);
        Assert.Equal("Behind schedule (2d)", cell.GetAttribute("title"));
        var mark = cell.QuerySelector(".mussel-gantt-late-mark")!;
        Assert.Equal(("!", "true"), (mark.TextContent, mark.GetAttribute("aria-hidden")));
        Assert.Equal("20%", cell.QuerySelector(".mussel-gantt-percent")!.TextContent);
        Assert.Equal("Delayed finish (1d)", Title(view, "m"));
        Assert.Equal("Delayed finish (0.5d)", Title(view, "one"));
        Assert.Equal("Behind schedule (2d)", Title(view, "g"));
        Assert.Null(Title(view, "b"));
        Assert.Null(Title(view, "early"));
        Assert.Empty(view.FindAll(".mussel-gantt-total .mussel-gantt-late-mark"));
        Assert.EndsWith("\n% Complete: 20%\nBehind schedule (2d)", view.Find(".mussel-gantt-task[data-id='a'] title").TextContent, StringComparison.Ordinal);
        Assert.Null(view.Find(".mussel-gantt-row[data-id='a'] .mussel-gantt-cell[data-col='Name']").GetAttribute("aria-description"));
    }

    [Fact]
    public void TheNameCellDescribesTheDelayWhenTheProgressColumnIsHidden()
    {
        var columns = GanttColumn.Defaults.Select(static x => x.Kind == GanttColumnKind.Progress ? x with { Visible = false } : x).ToList();

        var view = RenderView(Planned(), parameters => parameters.Add(static p => p.Columns, columns));

        Assert.Equal("Behind schedule (2d)", view.Find(".mussel-gantt-row[data-id='a'] .mussel-gantt-cell[data-col='Name']").GetAttribute("aria-description"));
        Assert.Null(view.Find(".mussel-gantt-row[data-id='b'] .mussel-gantt-cell[data-col='Name']").GetAttribute("aria-description"));
    }

    [Fact]
    public void TheProgressLineBendsOnlyAtLateAndAheadRows()
    {
        Assert.Empty(RenderView(Planned()).FindAll(".mussel-gantt-progress-line"));

        var view = RenderView(Planned(), static parameters => parameters.Add(static p => p.ShowProgressLine, true));
        var axis = view.Instance.Axis;
        var status = axis.XEnd(Nov(4));

        Assert.Equal(
            [
                Point(status, 0),
                Point(status, 14),
                Point(axis.X(Nov(3)), 42),
                Point(axis.X(Nov(3)), 70),
                Point(status, 98),
                Point(axis.X(Nov(3)) + 12, 126),
                Point(axis.X(Nov(4)) + 12, 154),
                Point(status, 182),
                Point(axis.X(Nov(11)), 210),
                Point(status, 238),
                Point(status, 252)
            ],
            view.Find("polyline.mussel-gantt-progress-line").GetAttribute("points")!.Split(' '));
    }

    [Fact]
    public void TodayCanBeTheDateOfProgress()
    {
        var gantt = Planned();
        gantt.SetStatusDate(null);
        var now = new FixedTime(new DateTimeOffset(2026, 11, 5, 9, 0, 0, TimeSpan.Zero));

        Assert.Empty(RenderView(gantt, parameters => parameters.Add(static p => p.TimeProvider, now)).FindAll(".mussel-gantt-late"));

        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TimeProvider, now).Add(static p => p.ProgressDate, GanttProgressDate.Today));
        Assert.Equal("Behind schedule (2d)", Title(view, "a"));
    }

    [Fact]
    public void TheMarksCanBeTurnedOffWhileTheLineStays()
    {
        var view = RenderView(Planned(), static parameters => parameters.Add(static p => p.ShowLateTasks, false).Add(static p => p.ShowProgressLine, true));

        Assert.Empty(view.FindAll(".mussel-gantt-late, .mussel-gantt-diamond-late, .mussel-gantt-late-mark"));
        Assert.Null(Title(view, "a"));
        Assert.Contains(Point(view.Instance.Axis.X(Nov(3)), 70), view.Find("polyline.mussel-gantt-progress-line").GetAttribute("points")!.Split(' '));
    }

    [Fact]
    public void TheTotalRowFillsItsProgressByWorkingDays()
    {
        var gantt = Create([Task("t", Nov(2), Nov(13)) with { Progress = 50 }]);

        var view = RenderView(gantt);

        Assert.Equal("120", view.Find(".mussel-gantt-bars .mussel-gantt-task:not([data-id]) rect.mussel-gantt-done").GetAttribute("width"));
    }

    [Fact]
    public async Task TheExportKeepsTheHatchingTheMarksAndTheLine()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Planned(), static parameters => parameters.Add(static p => p.ShowProgressLine, true));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.NotNull(svg.QuerySelector("polyline.mussel-gantt-progress-line"));
        var late = svg.QuerySelector(".mussel-gantt-task[data-id='a'] rect.mussel-gantt-late")!;
        var pattern = svg.QuerySelector(".mussel-gantt-task[data-id='a'] pattern.mussel-gantt-hatch")!;
        Assert.StartsWith("mussel-gantt-export-", pattern.Id, StringComparison.Ordinal);
        Assert.Equal($"url(#{pattern.Id})", late.GetAttribute("fill"));
        Assert.Equal(4, svg.QuerySelectorAll(".mussel-gantt-export-late").Count(static x => x.TextContent == "!"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private static Gantt Planned()
    {
        var gantt = Create(
            [
                Task("g", Nov(2), Nov(2)),
                Task("a", Nov(2), Nov(6), "g") with { Progress = 20 },
                Task("b", Nov(9), Nov(13), "g"),
                new GanttTask { Id = "m", Name = "m", Kind = GanttTaskKind.Milestone, Start = F(Nov(3)), Finish = F(Nov(3)), ParentId = "g" },
                Task("one", Nov(4), Nov(4)) with { Progress = 50 },
                Task("done", Nov(2), Nov(3)) with { Progress = 100 },
                Task("early", Nov(9), Nov(13)) with { Progress = 40 }
            ]);
        gantt.SetStatusDate(F(Nov(4)));
        gantt.ClearHistory();
        return gantt;
    }

    private static string Point(double x, double y) => $"{Svg.Number(x)},{Svg.Number(y)}";

    private static string? Title(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell[data-col='Progress']").GetAttribute("title");

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.ShowTotalRow, true).Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
