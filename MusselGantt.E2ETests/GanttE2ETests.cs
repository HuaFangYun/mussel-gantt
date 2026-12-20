namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class GanttE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private SamplePage? opened;

    public static TheoryData<string> Modes => ["server", "wasm"];

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTableAndTheTimelineAreDrawn(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await Expect(sample.Cell("needs", "Name")).ToHaveTextAsync("要件整理");
        await Expect(sample.Cell("needs", "Duration")).ToHaveTextAsync("5日");
        await Expect(sample.Bar("needs")).ToBeVisibleAsync();
        await Expect(sample.Bar("approve").Locator(".mussel-gantt-diamond")).ToHaveCountAsync(1);
        await Expect(sample.Bar("accept")).ToHaveClassAsync(new Regex("mussel-gantt-bad"));
        Assert.True(await sample.Page.Locator(".mussel-gantt-link").CountAsync() >= 10);
        var table = await SamplePage.RectAsync(sample.Table);
        var root = await SamplePage.RectAsync(sample.Root);
        Assert.Equal(root[0], table[0], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ScrollingDrawsTheRowsAndDaysThatComeIntoView(string mode)
    {
        var sample = await OpenAsync("large", mode);
        var start = await sample.ScrollAsync();

        await sample.ScrollToAsync(start[0] + 5000, 12000);
        await sample.WaitForWindowAsync();

        var table = await SamplePage.RectAsync(sample.Table);
        Assert.Equal((await SamplePage.RectAsync(sample.Root))[0], table[0], 0.5);
        Assert.True(await sample.NumberAsync("first") > 300);
        Assert.True(await sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-task").CountAsync() > 0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CtrlWheelZoomsAroundThePointer(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var x = table[0] + table[2] + 200;
        var before = await sample.NumberAsync("day-width");
        var scroll = await sample.ScrollAsync();
        var dayBefore = ((scroll[0] + 200) / before) + await sample.NumberAsync("origin");

        await sample.Mouse.MoveAsync((float)x, (float)(body[1] + 100));
        await sample.Keyboard.DownAsync("Control");
        for (var i = 0; i < 12; i++)
        {
            await sample.Mouse.WheelAsync(0, 100);
            await sample.Page.WaitForTimeoutAsync(16);
        }

        await sample.Keyboard.UpAsync("Control");
        await sample.Page.WaitForFunctionAsync("width => Number(document.querySelector('.mussel-gantt').dataset.dayWidth) < width", before);
        await Expect(sample.Scroller).Not.ToHaveClassAsync(new Regex("mussel-gantt-zooming"));

        var after = await sample.NumberAsync("day-width");
        scroll = await sample.ScrollAsync();
        var dayAfter = ((scroll[0] + 200) / after) + await sample.NumberAsync("origin");
        Assert.Equal("1", await sample.DataAsync("band"));
        Assert.Equal(dayBefore, dayAfter, 0.1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ProgressBarsLineUpAtTheLeftOfTheCell(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var lefts = new List<double>();
        var rights = new List<double>();

        foreach (var id in (string[])["needs", "data", "pages", "api"])
        {
            var meter = await sample.Cell(id, "Progress").Locator(".mussel-gantt-meter").BoundingBoxAsync();
            var percent = await sample.Cell(id, "Progress").Locator(".mussel-gantt-percent").BoundingBoxAsync();
            lefts.Add(meter!.X);
            rights.Add(percent!.X + percent.Width);
        }

        Assert.All(lefts, x => Assert.Equal(lefts[0], x, 0.5));
        Assert.All(rights, x => Assert.Equal(rights[0], x, 0.5));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ForcedColorsUseTheSystemColors(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Cell("design", "Name").ClickAsync();
        await sample.Cell("api", "Duration").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });

        foreach (var scheme in (ColorScheme[])[ColorScheme.Light, ColorScheme.Dark])
        {
            await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ColorScheme = scheme });
            var colors = await sample.Page.EvaluateAsync<Dictionary<string, string>>(
                """
                () => {
                    const system = name => {
                        const probe = document.createElement('div');
                        probe.style.forcedColorAdjust = 'none';
                        probe.style.color = name;
                        document.body.append(probe);
                        const value = getComputedStyle(probe).color;
                        probe.remove();
                        return value;
                    };
                    const style = (query, property, pseudo) => getComputedStyle(document.querySelector(query), pseudo ?? null).getPropertyValue(property);
                    return {
                        canvas: system('Canvas'),
                        text: system('CanvasText'),
                        gray: system('GrayText'),
                        highlight: system('Highlight'),
                        highlightText: system('HighlightText'),
                        rest: style(".mussel-gantt-bars .mussel-gantt-task[data-id='join'] rect.mussel-gantt-rest", 'fill'),
                        restStroke: style(".mussel-gantt-bars .mussel-gantt-task[data-id='join'] rect.mussel-gantt-rest", 'stroke'),
                        done: style(".mussel-gantt-bars .mussel-gantt-task[data-id='data'] rect.mussel-gantt-done", 'fill'),
                        label: style(".mussel-gantt-bars .mussel-gantt-task[data-id='data'] .mussel-gantt-label", 'fill'),
                        link: style('.mussel-gantt-chart .mussel-gantt-link', 'stroke'),
                        offDays: style('.mussel-gantt-off-days', 'fill'),
                        selected: style(".mussel-gantt-bars .mussel-gantt-task[data-id='api'] rect.mussel-gantt-rest", 'stroke'),
                        range: style('.mussel-gantt-cell.mussel-gantt-range', 'background-color'),
                        rangeText: style('.mussel-gantt-cell.mussel-gantt-range', 'color'),
                        toggle: style('.mussel-gantt-toggle', 'border-right-color', '::before'),
                        meter: style(".mussel-gantt-row[data-id='needs'] .mussel-gantt-meter > span", 'background-color'),
                        markerLine: style('.mussel-gantt-chart .mussel-gantt-marker-line', 'stroke'),
                        period: style('.mussel-gantt-chart .mussel-gantt-period', 'fill'),
                        periodEdge: style('.mussel-gantt-chart .mussel-gantt-period-edge', 'stroke'),
                        periodEdgeDisplay: style('.mussel-gantt-chart .mussel-gantt-period-edge', 'display'),
                        markerFlag: style('.mussel-gantt-scale .mussel-gantt-marker-flag rect', 'fill'),
                        markerFlagText: style('.mussel-gantt-scale .mussel-gantt-marker-flag text', 'fill'),
                        periodFlag: style('.mussel-gantt-scale .mussel-gantt-period-flag rect', 'fill'),
                        periodFlagText: style('.mussel-gantt-scale .mussel-gantt-period-flag text', 'fill')
                    };
                }
                """);

            Assert.NotEqual(colors["canvas"], colors["text"]);
            Assert.Equal(colors["canvas"], colors["rest"]);
            Assert.Equal(colors["text"], colors["restStroke"]);
            Assert.Equal(colors["text"], colors["done"]);
            Assert.Equal(colors["text"], colors["label"]);
            Assert.Equal(colors["text"], colors["link"]);
            Assert.Equal(colors["gray"], colors["offDays"]);
            Assert.Equal(colors["highlight"], colors["selected"]);
            Assert.Equal((colors["highlight"], colors["highlightText"]), (colors["range"], colors["rangeText"]));
            Assert.Equal("rgba(0, 0, 0, 0)", colors["toggle"]);
            Assert.Equal(colors["text"], colors["meter"]);
            Assert.Equal(colors["text"], colors["markerLine"]);
            Assert.Equal(("none", colors["text"], "inline"), (colors["period"], colors["periodEdge"], colors["periodEdgeDisplay"]));
            Assert.Equal((colors["text"], colors["canvas"]), (colors["markerFlag"], colors["markerFlagText"]));
            Assert.Equal((colors["text"], colors["canvas"]), (colors["periodFlag"], colors["periodFlagText"]));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task MarkersAndPeriodsShowInTheChartAndTheScale(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var line = sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-marker-line");
        var period = sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-period");
        var flag = sample.Page.Locator(".mussel-gantt-scale .mussel-gantt-marker-flag text");

        await Expect(flag).ToHaveTextAsync("リリース判定");
        await Expect(sample.Page.Locator(".mussel-gantt-scale .mussel-gantt-period-flag text")).ToHaveTextAsync("スプリント 2");
        await Expect(line).ToHaveCSSAsync("stroke-dasharray", "4px, 3px");
        await Expect(line).ToHaveCSSAsync("pointer-events", "none");
        await Expect(period).ToHaveCSSAsync("fill", new Regex(@"/ 0\.12\)$"));
        await Expect(period).ToHaveCSSAsync("pointer-events", "none");
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-period-edge")).ToHaveCSSAsync("display", "none");
        await Expect(flag).ToHaveCSSAsync("fill", "rgb(255, 255, 255)");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheScaleFollowsTheFontSize(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var day = sample.Page.Locator(".mussel-gantt-scale .mussel-gantt-day").First;
        var viewport = sample.Page.ViewportSize!;

        await Expect(day).ToHaveCSSAsync("font-size", "10px");
        await sample.Root.EvaluateAsync("e => e.style.setProperty('--mussel-gantt-font', '14px sans-serif')");
        await Expect(day).ToHaveCSSAsync("font-size", new Regex(@"^11\.66\d*px$"));
        Assert.Equal("0", await sample.DataAsync("band"));

        await sample.Root.EvaluateAsync("e => e.style.setProperty('--mussel-gantt-font', '16px sans-serif')");
        await sample.Page.SetViewportSizeAsync(viewport.Width - 40, viewport.Height);

        await Expect(sample.Root).ToHaveAttributeAsync("data-band", "1");
        await Expect(sample.Page.Locator(".mussel-gantt-scale .mussel-gantt-day")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TableColumnsShiftWhileTheNumberColumnStays(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var name = await SamplePage.RectAsync(sample.Cell("needs", "Name"));
        var number = await SamplePage.RectAsync(sample.Cell("needs", "Number"));

        await sample.Mouse.MoveAsync((float)(name[0] + 20), (float)(name[1] + 5));
        await sample.Keyboard.DownAsync("Shift");
        await sample.Mouse.WheelAsync(0, 150);
        await sample.Keyboard.UpAsync("Shift");
        await sample.Page.WaitForFunctionAsync("() => document.querySelector('.mussel-gantt-table').style.getPropertyValue('--mussel-gantt-shift') !== '-0px' && document.querySelector('.mussel-gantt-table').style.getPropertyValue('--mussel-gantt-shift') !== '0px'");

        var shiftedName = await SamplePage.RectAsync(sample.Cell("needs", "Name"));
        var shiftedNumber = await SamplePage.RectAsync(sample.Cell("needs", "Number"));
        Assert.Equal(name[0] - 150, shiftedName[0], 0.5);
        Assert.Equal(number[0], shiftedNumber[0], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheSplitterAndTheColumnBordersChangeWidths(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var table = await SamplePage.RectAsync(sample.Table);

        await DragAsync(sample, table[0] + table[2], table[1] + 200, 80);
        await sample.Page.WaitForFunctionAsync("width => document.querySelector('.mussel-gantt').style.getPropertyValue('--mussel-gantt-table-width') === `${width}px`", Math.Round(table[2] + 80));

        var header = await SamplePage.RectAsync(sample.ColumnHeader("Name"));
        await DragAsync(sample, header[0] + header[2] - 1, header[1] + (header[3] / 2), -60);
        await sample.Page.WaitForFunctionAsync("width => document.querySelector('.mussel-gantt').style.getPropertyValue('--mussel-gantt-col-1') === `${width}px`", Math.Round(header[2] - 60));
        Assert.Equal(header[2] - 60, (await SamplePage.RectAsync(sample.Cell("needs", "Name")))[2], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task GroupsCollapseAndExpand(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(sample.Row("plan")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(sample.Bar("needs")).ToHaveCountAsync(0);

        await sample.Toggle("plan").ClickAsync();
        await Expect(sample.Row("needs")).ToHaveCountAsync(1);
        await Expect(sample.Row("plan")).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Fact]
    public async Task OnANarrowScreenThePageButtonsTakeTheSecondRowOfTheTopBar()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var bar = page.Locator(".layout-bar");
        var title = page.Locator(".layout-title");
        var pages = page.Locator(".page-switch");
        var mode = page.Locator(".mode-switch");

        await page.SetViewportSizeAsync(721, 860);
        var wideTitle = await title.BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
        var widePages = await pages.BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
        Assert.True(widePages.Y < wideTitle.Y + wideTitle.Height);

        foreach (var width in new[] { 720, 412, 360 })
        {
            await page.SetViewportSizeAsync(width, 860);
            Assert.True(await bar.EvaluateAsync<bool>("(element) => element.scrollWidth <= element.clientWidth"));
            var heights = await page.Locator(".layout-bar .page, .layout-bar .mode").EvaluateAllAsync<double[]>("(elements) => elements.map((element) => Math.round(element.getBoundingClientRect().height))");
            Assert.Single(heights.Distinct());
            var narrowTitle = await title.BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
            var narrowPages = await pages.BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
            var narrowMode = await mode.BoundingBoxAsync() ?? throw new InvalidOperationException("The switch is not shown.");
            var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The bar is not shown.");
            Assert.True(narrowMode.Y < narrowTitle.Y + narrowTitle.Height);
            Assert.InRange(narrowMode.X + narrowMode.Width, box.X + box.Width - 17, box.X + box.Width - 15);
            Assert.InRange(narrowPages.Y - (narrowMode.Y + narrowMode.Height), 7, 9);
        }
    }

    [Fact]
    public async Task WhenTheFirstRowOfTheTopBarIsFullTheModeSwitchTakesTheRightOfTheSecondRow()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var bar = page.Locator(".layout-bar");

        await page.SetViewportSizeAsync(320, 860);
        Assert.True(await bar.EvaluateAsync<bool>("(element) => element.scrollWidth <= element.clientWidth"));
        var title = await page.Locator(".layout-title").BoundingBoxAsync() ?? throw new InvalidOperationException("The title is not shown.");
        var pages = await page.Locator(".page-switch").BoundingBoxAsync() ?? throw new InvalidOperationException("The pages are not shown.");
        var mode = await page.Locator(".mode-switch").BoundingBoxAsync() ?? throw new InvalidOperationException("The switch is not shown.");
        var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The bar is not shown.");
        Assert.True(mode.Y >= title.Y + title.Height);
        Assert.InRange(mode.X + mode.Width, box.X + box.Width - 17, box.X + box.Width - 15);
        Assert.InRange(pages.Y - (mode.Y + mode.Height), 7, 9);
    }

    private static async Task DragAsync(SamplePage sample, double x, double y, double dx)
    {
        await sample.Mouse.MoveAsync((float)x, (float)y).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync((float)(x + dx), (float)y, new() { Steps = 8 }).ConfigureAwait(true);
        await sample.Mouse.UpAsync().ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
