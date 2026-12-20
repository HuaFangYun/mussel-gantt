namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class OperationE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task DraggingABarMovesItAndKeepsItsWorkingDays(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var start = await sample.DayAsync("api", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("api");
        var version = await sample.VersionAsync();

        await sample.DragAsync(shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2), shape[0] + (shape[2] / 2) + (5 * width), shape[1] + (shape[3] / 2));
        await sample.WaitForSettledAsync(version);

        Assert.Equal(NextWorkingDay(start + 5), await sample.DayAsync("api", "start"));
        await Expect(sample.Cell("api", "Duration")).ToHaveTextAsync("6日");
        await Expect(sample.Page.Locator(".mussel-gantt-notice")).ToHaveTextAsync(new Regex("^[0-9]+ 件のタスクの日程を変更しました$"));
        Assert.True(await sample.DayAsync("join", "start") > await sample.DayAsync("api", "finish"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheEndsAndTheProgressChangeOnlyTheirValue(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("pages");
        var start = await sample.DayAsync("pages", "start");
        var finish = await sample.DayAsync("pages", "finish");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("pages");
        var version = await sample.VersionAsync();

        await sample.DragAsync(shape[0] + shape[2] - 2, shape[1] + (shape[3] / 2), shape[0] + shape[2] - 2 + (3 * width), shape[1] + (shape[3] / 2));
        await sample.WaitForSettledAsync(version);

        Assert.Equal(start, await sample.DayAsync("pages", "start"));
        Assert.Equal(PreviousWorkingDay(finish + 3), await sample.DayAsync("pages", "finish"));
        var done = await SamplePage.RectAsync(sample.Bar("pages").Locator(".mussel-gantt-done"));
        shape = await sample.ShapeAsync("pages");
        version = await sample.VersionAsync();
        await sample.DragAsync(done[0] + done[2], shape[1] + shape[3] - 2, done[0] + done[2] + (4 * width), shape[1] + shape[3] - 2);
        await sample.WaitForSettledAsync(version);

        Assert.True(await sample.DayAsync("pages", "progress") > 10);
        Assert.Equal(start, await sample.DayAsync("pages", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheProgressHandleOfABarEndingInsideADaySitsAtTheEndOfTheProgress(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("data");
        var version = await sample.VersionAsync();
        await sample.Cell("data", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("1.5");
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);
        await Expect(sample.Cell("data", "Duration")).ToHaveTextAsync("1.5日");

        var shape = await sample.ShapeAsync("data");
        await sample.Mouse.ClickAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));
        var knob = sample.Page.Locator(".mussel-gantt-progress-knob");
        await Expect(knob).ToHaveCountAsync(1);

        var done = sample.Bar("data").Locator(".mussel-gantt-done");
        var gap = await KnobGapAsync(done);
        for (var i = 0; (i < 20) && (Math.Abs(gap) > 0.5); i++)
        {
            await sample.Page.WaitForTimeoutAsync(100);
            gap = await KnobGapAsync(done);
        }

        Assert.InRange(gap, -0.5, 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingOnTheEmptyRowAddsATask(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var count = await sample.Rows.CountAsync();
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0], 100_000);
        await sample.WaitForWindowAsync();
        var empty = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new"));
        var table = await SamplePage.RectAsync(sample.Table);
        var x = table[0] + table[2] + 100;
        var version = await sample.VersionAsync();

        await sample.DragAsync(x, empty[1] + (empty[3] / 2), x + 60, empty[1] + (empty[3] / 2));
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Rows).ToHaveCountAsync(count + 1);
        await Expect(sample.Page.Locator(".mussel-gantt-cell.mussel-gantt-active[data-col='Name']")).ToHaveTextAsync(string.Empty);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingFromAConnectorAddsADependency(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var from = await sample.ShapeAsync("needs");
        var to = await sample.ShapeAsync("data");
        var version = await sample.VersionAsync();

        await sample.DragAsync(from[0] + from[2] + 10, from[1] + (from[3] / 2), to[0] + 4, to[1] + (to[3] / 2));
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("data", "Predecessors")).ToHaveTextAsync(new Regex("^2,|,2(,|$)|^2FS"));
        Assert.Equal(1, await sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='needs'][data-to='data']").CountAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ClickingTwoEndsAddsADependency(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var from = await sample.ShapeAsync("survey");
        var to = await sample.ShapeAsync("data");
        var version = await sample.VersionAsync();

        await sample.Mouse.ClickAsync((float)(from[0] - 10), (float)(from[1] + (from[3] / 2)));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        await sample.Mouse.ClickAsync((float)(to[0] + to[2] - 4), (float)(to[1] + (to[3] / 2)));
        await sample.WaitForSettledAsync(version);

        Assert.Equal("3", await sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='survey'][data-to='data']").GetAttributeAsync("data-type"));
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task MovingWhileLinkingKeepsOneTagAndEscapeRemovesIt(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var from = await sample.ShapeAsync("survey");
        var to = await sample.ShapeAsync("data");
        var tags = sample.Page.Locator(".mussel-gantt-tag");

        await sample.Mouse.ClickAsync((float)(from[0] - 10), (float)(from[1] + (from[3] / 2)));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        await sample.Mouse.MoveAsync((float)(to[0] + 4), (float)(to[1] + (to[3] / 2)), new() { Steps = 10 });
        await Expect(tags).ToHaveCountAsync(1);

        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        await Expect(tags).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheLineWhileLinkingFollowsThePointerWhenTheWheelScrollsTheTimeline(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var from = await sample.ShapeAsync("survey");
        var scroller = await SamplePage.RectAsync(sample.Scroller);
        var scroll = await sample.ScrollAsync();
        var line = sample.Page.Locator(".mussel-gantt-link-temp");

        await sample.Mouse.ClickAsync((float)(from[0] - 10), (float)(from[1] + (from[3] / 2)));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-linking"));
        await sample.Mouse.MoveAsync((float)(scroller[0] + scroll[2] - 60), (float)(from[1] + (from[3] / 2)), new() { Steps = 10 });
        await Expect(line).ToHaveCountAsync(1);
        var before = LineEnd(await line.GetAttributeAsync("d") ?? string.Empty);
        await sample.Mouse.WheelAsync(100, 0);
        await sample.Page.WaitForFunctionAsync("left => document.querySelector('.mussel-gantt-scroller').scrollLeft >= left + 99.5", scroll[0]);
        await sample.Page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        var after = LineEnd(await line.GetAttributeAsync("d") ?? string.Empty);
        Assert.InRange(after[0] - before[0], 99, 101);
        Assert.InRange(after[1] - before[1], -1, 1);
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-linking"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TargetsThatCannotBeConnectedShowTheirReason(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("screens");
        var from = await sample.ShapeAsync("join");
        var to = await sample.ShapeAsync("screens");
        var links = await sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link").CountAsync();

        await sample.Mouse.MoveAsync((float)(from[0] - 10), (float)(from[1] + (from[3] / 2)));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(to[0] + 4), (float)(to[1] + (to[3] / 2)), new() { Steps = 10 });
        await Expect(sample.Page.Locator(".mussel-gantt-target-bad")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync("依存が循環します");
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-reason")).ToHaveTextAsync("依存が循環します");
        Assert.Equal(links, await sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link").CountAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ASelectedLineIsDeletedWithTheDeleteKey(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var point = await sample.LinkPointAsync("pages", "join");
        var version = await sample.VersionAsync();

        await sample.Mouse.ClickAsync((float)point[0], (float)point[1]);
        await Expect(sample.Page.Locator(".mussel-gantt-link-selected")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Delete");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='pages'][data-to='join']")).ToHaveCountAsync(0);
        await Expect(sample.Cell("join", "Predecessors")).ToHaveTextAsync("11");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheDependencyWindowChangesTheType(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var point = await sample.LinkPointAsync("pages", "join");
        var version = await sample.VersionAsync();

        await sample.Mouse.DblClickAsync((float)point[0], (float)point[1]);
        await Expect(sample.Page.Locator(".mussel-gantt-dialog")).ToBeVisibleAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-dialog-value").First).ToHaveTextAsync("10 画面作成");
        await sample.Page.Locator(".mussel-gantt-dialog-type").SelectOptionAsync("2");
        await sample.Page.Locator(".mussel-gantt-dialog-ok").ClickAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-dialog")).ToHaveCountAsync(0);
        await Expect(sample.Cell("join", "Predecessors")).ToHaveTextAsync("10FF,11");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingTheEndOfASelectedLineReconnectsIt(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var point = await sample.LinkPointAsync("pages", "join");
        var to = await sample.ShapeAsync("api");

        await sample.Mouse.ClickAsync((float)point[0], (float)point[1]);
        await Expect(sample.Page.Locator(".mussel-gantt-link-handle")).ToHaveCountAsync(2);
        var version = await sample.VersionAsync();
        await sample.DragAsync(point[4], point[5], to[0] + 4, to[1] + (to[3] / 2));
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='pages'][data-to='join']")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='pages'][data-to='api']")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheMenuDeletesAndUndoBringsTheTaskBack(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var shape = await sample.ShapeAsync("data");
        var count = await sample.Rows.CountAsync();

        await sample.Mouse.ClickAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)), new() { Button = MouseButton.Right });
        await sample.MenuItem("削除").ClickAsync();
        await Expect(sample.Rows).ToHaveCountAsync(count - 1);
        await sample.Keyboard.PressAsync("Control+z");

        await Expect(sample.Rows).ToHaveCountAsync(count);
        await Expect(sample.Row("data")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task EscapeCancelsADrag(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var start = await sample.DayAsync("data", "start");
        var shape = await sample.ShapeAsync("data");

        await sample.Mouse.MoveAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(shape[0] + (shape[2] / 2) + 120), (float)(shape[1] + (shape[3] / 2)), new() { Steps = 8 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(start, await sample.DayAsync("data", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task KeysMoveInsertAndSelectTasks(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var start = await sample.DayAsync("data", "start");
        var count = await sample.Rows.CountAsync();

        await sample.Cell("data", "Number").ClickAsync();
        var version = await sample.VersionAsync();
        await sample.Keyboard.PressAsync("Alt+ArrowRight");
        await sample.WaitForSettledAsync(version);
        Assert.Equal(NextWorkingDay(start + 1), await sample.DayAsync("data", "start"));
        await sample.Keyboard.PressAsync("Insert");
        await Expect(sample.Rows).ToHaveCountAsync(count + 1);
        await sample.Keyboard.PressAsync("Control+a");

        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-selected")).ToHaveCountAsync(await sample.Rows.CountAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ReadOnlyViewsDoNotDrag(string mode)
    {
        var sample = await OpenAsync("?readonly=true", mode);
        var start = await sample.DayAsync("data", "start");
        var shape = await sample.ShapeAsync("data");

        await sample.Mouse.MoveAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)));
        await Expect(sample.Page.Locator(".mussel-gantt-connector")).ToHaveCountAsync(0);
        await sample.DragAsync(shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2), shape[0] + (shape[2] / 2) + 100, shape[1] + (shape[3] / 2));
        await sample.Page.WaitForTimeoutAsync(300);

        Assert.Equal(start, await sample.DayAsync("data", "start"));
        await Expect(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RefusedChangesComeBackWithTheReason(string mode)
    {
        var sample = await OpenAsync("?refuse=true", mode);
        var start = await sample.DayAsync("data", "start");
        var shape = await sample.ShapeAsync("data");
        var width = await sample.NumberAsync("day-width");

        await sample.DragAsync(shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2), shape[0] + (shape[2] / 2) + (7 * width), shape[1] + (shape[3] / 2));

        await Expect(sample.Page.Locator(".mussel-gantt-reason")).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        Assert.Equal(start, await sample.DayAsync("data", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task WaitModeShowsThePendingShapeUntilTheAnswer(string mode)
    {
        var sample = await OpenAsync("?commit=wait", mode);
        var start = await sample.DayAsync("data", "start");
        var shape = await sample.ShapeAsync("data");
        var width = await sample.NumberAsync("day-width");
        var version = await sample.VersionAsync();

        await sample.DragAsync(shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2), shape[0] + (shape[2] / 2) + (7 * width), shape[1] + (shape[3] / 2));

        await Expect(sample.Page.Locator(".mussel-gantt-ghost[data-pending]")).ToHaveCountAsync(1);
        await sample.WaitForSettledAsync(version);
        Assert.Equal(NextWorkingDay(start + 7), await sample.DayAsync("data", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ColumnsHideAndShowFromTheMenu(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.ColumnHeader("Duration").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(sample.MenuItem("切り取り")).ToHaveCountAsync(0);
        await sample.MenuItem("列を非表示").ClickAsync();
        await Expect(sample.ColumnHeader("Duration")).ToHaveCountAsync(0);
        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「期間」を表示").ClickAsync();

        await Expect(sample.ColumnHeader("Duration")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheMenuShowsTheTaskPathThatFollowsTheActiveTask(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var shape = await sample.ShapeAsync("api");
        var dimmed = new Regex("mussel-gantt-off-path");

        await sample.Mouse.ClickAsync((float)(shape[0] + (shape[2] / 2)), (float)(shape[1] + (shape[3] / 2)), new() { Button = MouseButton.Right });
        await Expect(sample.MenuItem("タスクパス")).ToHaveAttributeAsync("aria-checked", "false");
        await sample.MenuItem("タスクパス").ClickAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='review'][data-to='api']")).ToHaveClassAsync(new Regex("mussel-gantt-path-predecessor"));
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link[data-from='api'][data-to='join']")).ToHaveClassAsync(new Regex("mussel-gantt-path-successor"));
        await Expect(sample.Bar("pages")).ToHaveClassAsync(dimmed);
        await Expect(sample.Bar("api")).Not.ToHaveClassAsync(dimmed);

        await sample.Cell("pages", "Name").ClickAsync();
        await Expect(sample.Bar("api")).ToHaveClassAsync(dimmed);
        await sample.Keyboard.PressAsync("ArrowDown");
        await Expect(sample.Bar("pages")).ToHaveClassAsync(dimmed);
        await Expect(sample.Bar("api")).Not.ToHaveClassAsync(dimmed);

        await sample.Cell("api", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(sample.MenuItem("タスクパス")).ToHaveAttributeAsync("aria-checked", "true");
        await sample.MenuItem("タスクパス").ClickAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-off-path")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheMenuShowsTheCriticalPathAndTheSlack(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(sample.MenuItem("クリティカルパス")).ToHaveAttributeAsync("aria-checked", "false");
        await sample.MenuItem("クリティカルパス").ClickAsync();

        await Expect(sample.Bar("api").Locator("rect.mussel-gantt-critical-mark")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(".mussel-gantt-chart .mussel-gantt-link-critical[data-from='review'][data-to='pages']")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(".mussel-gantt-bars rect.mussel-gantt-slack")).ToHaveCountAsync(0);

        await sample.Cell("api", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("4");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Bar("api").Locator("rect.mussel-gantt-slack")).ToHaveCountAsync(1);
        await Expect(sample.Bar("api").Locator("rect.mussel-gantt-critical-mark")).ToHaveCountAsync(0);

        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「総余裕期間」を表示").ClickAsync();

        await Expect(sample.ColumnHeader("Slack")).ToHaveCountAsync(1);
        await Expect(sample.Cell("api", "Slack")).ToHaveTextAsync("1日");
        await Expect(sample.Cell("join", "Slack")).ToHaveTextAsync("-2日");

        await sample.Cell("data", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(sample.MenuItem("クリティカルパス")).ToHaveAttributeAsync("aria-checked", "true");
        await sample.MenuItem("クリティカルパス").ClickAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-critical-mark")).ToHaveCountAsync(0);
    }

    private static int NextWorkingDay(int day)
    {
        var date = DateOnly.FromDayNumber(day);
        return date.DayOfWeek switch
        {
            DayOfWeek.Saturday => day + 2,
            DayOfWeek.Sunday => day + 1,
            _ => day
        };
    }

    private static int PreviousWorkingDay(int day)
    {
        var date = DateOnly.FromDayNumber(day);
        return date.DayOfWeek switch
        {
            DayOfWeek.Saturday => day - 1,
            DayOfWeek.Sunday => day - 2,
            _ => day
        };
    }

    private static Task<double> KnobGapAsync(ILocator done) =>
        done.EvaluateAsync<double>("e => { const knob = document.querySelector('.mussel-gantt-progress-knob').getBoundingClientRect(); return knob.x + (knob.width / 2) - e.getBoundingClientRect().right; }");

    private static double[] LineEnd(string path)
    {
        var end = path[(path.IndexOf('L', StringComparison.Ordinal) + 1)..].Split(' ');
        return [Double.Parse(end[0], CultureInfo.InvariantCulture), Double.Parse(end[1], CultureInfo.InvariantCulture)];
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
