namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ExportTests : BunitContext
{
    private const string TooLargeExport = """{"id":1,"empty":false,"tooLarge":true}""";

    private const string EmptyExport = """{"id":1,"empty":true,"tooLarge":false}""";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public ExportTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task TheExportDrawsEveryRowAndTheShownColumnsUntilTheScriptAnswers()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Many(200), static parameters => parameters.Add(static p => p.ShowTotalRow, true));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.True(view.FindAll(".mussel-gantt-scroller .mussel-gantt-task").Count < 200);
        Assert.Equal(201, svg.QuerySelectorAll(".mussel-gantt-task").Length);
        Assert.Equal(["#", "Task Name", "Duration", "Start", "Finish", "Predecessors", "Resource Names", "% Complete"], svg.QuerySelectorAll(".mussel-gantt-export-title").Select(static x => x.TextContent));
        Assert.Equal([.. Enumerable.Range(0, 201).Select(static x => x.ToString(CultureInfo.InvariantCulture))], svg.QuerySelectorAll(".mussel-gantt-export-muted").Select(static x => x.TextContent));
        Assert.Contains(svg.QuerySelectorAll(".mussel-gantt-export-text"), static x => x.TextContent == "t199");

        await view.InvokeAsync(() => export.SetResult(TooLargeExport));
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Null(result.Content);
        Assert.Equal("The image is too large for the browser to draw.", result.Error!.Message);
        Assert.Empty(view.FindAll(".mussel-gantt-export"));
    }

    [Fact]
    public async Task ImageOptionsReachTheScriptAndAJpegAlwaysHasABackground()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportImageAsync(new GanttImageExportOptions { Format = GanttImageFormat.Jpeg, Scale = 3, Quality = 0.5, Background = GanttExportBackground.Transparent, IncludeTable = false });
        });

        var options = (JsonElement)controller.Invocations["exportGantt"][0].Arguments[0]!;
        Assert.Equal(("jpeg", true, true, 3d, 0.5d), (options.GetProperty("format").GetString(), options.GetProperty("background").GetBoolean(), options.GetProperty("fonts").GetBoolean(), options.GetProperty("scale").GetDouble(), options.GetProperty("quality").GetDouble()));
        Assert.Empty(view.FindAll(".mussel-gantt-export .mussel-gantt-export-title"));
        Assert.Equal("0", view.Find(".mussel-gantt-export svg > svg").GetAttribute("x"));

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Null(result.Content);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData(Double.NaN, Double.NaN, 1, 0.92)]
    [InlineData(Double.PositiveInfinity, Double.NegativeInfinity, 1, 0.92)]
    [InlineData(0, -0.1, 1, 0.92)]
    [InlineData(-2, 1.5, 1, 0.92)]
    [InlineData(0.5, 0, 0.5, 0)]
    [InlineData(4, 1, 4, 1)]
    public async Task AScaleOrAQualityOutOfItsRangeCountsAsItsDefault(double scale, double quality, double sentScale, double sentQuality)
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportImageAsync(new GanttImageExportOptions { Scale = scale, Quality = quality });
        });

        var options = (JsonElement)controller.Invocations["exportGantt"][0].Arguments[0]!;
        Assert.Equal((sentScale, sentQuality), (options.GetProperty("scale").GetDouble(), options.GetProperty("quality").GetDouble()));
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SvgOptionsReachTheScript()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync(new GanttSvgExportOptions { Background = GanttExportBackground.Transparent, EmbedFonts = true });
        });

        var options = (JsonElement)controller.Invocations["exportGantt"][0].Arguments[0]!;
        Assert.Equal(("svg", false, true), (options.GetProperty("format").GetString(), options.GetProperty("background").GetBoolean(), options.GetProperty("fonts").GetBoolean()));
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    [Fact]
    public async Task TheViewRangeComesFromTheScript()
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.Setup<int[]>("visibleDays", static _ => true).SetResult([10, 19]);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync(new GanttSvgExportOptions { Range = GanttExportRange.Visible });
        });

        var width = view.Instance.Axis.DayWidth;
        Assert.Equal($"{Svg.Number(10 * width)} 0 {Svg.Number(10 * width)} {Svg.Number(5 * view.Instance.RowHeight)}", view.Find(".mussel-gantt-export svg.mussel-gantt-chart").GetAttribute("viewBox"));
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    [Fact]
    public async Task TheTaskRangeStartsADayBeforeTheFirstTaskAndCoversTheLabels()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync();
        });

        var axis = view.Instance.Axis;
        var box = view.Find(".mussel-gantt-export svg.mussel-gantt-chart").GetAttribute("viewBox")!.Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(axis.X(Nov(1)), box[0]);
        Assert.True(box[0] + box[2] > axis.XEnd(Nov(13)) + 6);
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    [Fact]
    public async Task AtTheHourPrecisionTheExportShowsTheHourBandTheOffHoursAndTheTimes()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = Create([new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 10), Finish = At(Nov(3), 15) }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 600));

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        Assert.Contains(svg.QuerySelectorAll(".mussel-gantt-lower text"), static x => x.TextContent == "13");
        Assert.NotEmpty(svg.QuerySelectorAll(".mussel-gantt-off-days"));
        Assert.Contains(svg.QuerySelectorAll(".mussel-gantt-export-text"), static x => x.TextContent == "Mon 11/2/2026 10:00");
        Assert.Contains(svg.QuerySelectorAll(".mussel-gantt-export-text"), static x => x.TextContent == "12h");
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    [Fact]
    public async Task AnExportWiderThanTheLimitIsRefusedBeforeItIsDrawn()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Create([new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 10), Finish = At(Nov(2).AddYears(2), 15) }]);
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 2400));

        var svg = await view.InvokeAsync(() => view.Instance.ExportSvgAsync());
        var image = await view.InvokeAsync(() => view.Instance.ExportImageAsync());

        Assert.Equal((null, GanttReasonKind.TooLarge), (svg.Content, svg.Error?.Kind));
        Assert.Equal((null, GanttReasonKind.TooLarge), (image.Content, image.Error?.Kind));
        Assert.Empty(controller.Invocations["exportGantt"]);
        Assert.Empty(view.FindAll(".mussel-gantt-export"));
    }

    [Fact]
    public async Task TheDrawnLoadCellsOfTheResourceRowsCountTowardTheLimitOfAnExport()
    {
        var controller = module.SetupModule("attach", static _ => true);
        controller.Setup<int[]>("visibleDays", static _ => true).SetResult([10, 40]);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            for (var i = 0; i < 50; i++)
            {
                gantt.Add(new GanttResource { Id = $"r{i}", Name = $"r{i}" });
            }

            gantt.Add(Task("a", Nov(2), Nov(2).AddYears(10)) with { Assignments = [.. Enumerable.Range(0, 50).Select(static i => new GanttAssignment($"r{i}"))] });
        }

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.DayWidth, 20));

        var all = await view.InvokeAsync(() => view.Instance.ExportSvgAsync());

        Assert.Equal((null, GanttReasonKind.TooLarge), (all.Content, all.Error?.Kind));
        Assert.Empty(controller.Invocations["exportGantt"]);

        await view.InvokeAsync(() =>
        {
            _ = view.Instance.ExportSvgAsync(new GanttSvgExportOptions { Range = GanttExportRange.Visible });
        });

        Assert.Single(controller.Invocations["exportGantt"]);
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
    }

    [Fact]
    public async Task LoadCellsWithoutWorkDoNotCountTowardTheLimitOfAnExport()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            for (var i = 0; i < 30; i++)
            {
                gantt.Add(new GanttResource { Id = $"r{i}", Name = $"r{i}" });
            }

            gantt.Add(Task("a", Nov(2), Nov(2).AddYears(10)) with { Assignments = [new GanttAssignment("r0")] });
        }

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.ViewMode, GanttViewMode.Resources).Add(static p => p.DayWidth, 20));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        Assert.Single(controller.Invocations["exportGantt"]);
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task OnlyTheDaysOnWhichARowCalendarDiffersCountTowardTheLimitOfAnExport()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "holiday", Days = [new GanttCalendarDay { Date = Nov(11), Kind = GanttDayKind.NonWorking }] }], GanttCalendar.Default.Id);
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "r", Name = "r", CalendarId = "holiday" });
            for (var i = 0; i < 150; i++)
            {
                gantt.Add(Task($"t{i}", Nov(2), Nov(2).AddYears(2)) with { Assignments = [new GanttAssignment("r")] });
            }
        }

        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.DayWidth, 24));
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        Assert.Single(controller.Invocations["exportGantt"]);
        Assert.Equal(150, view.Find(".mussel-gantt-export svg .mussel-gantt-row-off").GetAttribute("d")!.Count(static x => x == 'M'));
        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task AGanttWithoutTasksExportsNothing()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(new Gantt());

        var result = await view.InvokeAsync(() => view.Instance.ExportSvgAsync());

        Assert.Null(result.Content);
        Assert.Null(result.Error);
        Assert.Empty(controller.Invocations["exportGantt"]);
    }

    [Fact]
    public async Task ProgressMetersLineUpAtTheLeftOfTheColumn()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var export = controller.Setup<string>("exportGantt", static _ => true);
        var view = RenderView(Sample());
        Task<GanttExportResult>? pending = null;

        await view.InvokeAsync(() =>
        {
            pending = view.Instance.ExportSvgAsync();
        });

        var svg = view.Find(".mussel-gantt-export svg");
        var meters = svg.QuerySelectorAll(".mussel-gantt-export-meter").Select(static x => x.GetAttribute("x")).ToArray();
        Assert.True(meters.Length > 2);
        Assert.Single(meters.Distinct());
        Assert.Equal(meters[0], svg.QuerySelector(".mussel-gantt-export-done")!.GetAttribute("x"));
        Assert.Single(svg.QuerySelectorAll(".mussel-gantt-export-text.mussel-gantt-export-end").Where(static x => x.TextContent.EndsWith('%', StringComparison.Ordinal)).Select(static x => x.GetAttribute("x")).Distinct());

        await view.InvokeAsync(() => export.SetResult(EmptyExport));
        await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
