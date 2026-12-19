namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class DropE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly Regex Range = new("^(?<start>\\S+) – (?<finish>\\S+)\\s+(?<length>\\S+)$");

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
    public async Task ATaskDroppedOnAPersonTakesTheDatesOfItsPreviewAndLeavesTheList(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var source = Source(sample, "要件のヒアリング");
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "sato"));

        await LiftAsync(sample, source, x, Y(person));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        await Expect(Ghost(sample)).ToBeHiddenAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-label")).ToHaveTextAsync("要件のヒアリング");
        var tag = await sample.Page.Locator(".mussel-gantt-tag").TextContentAsync() ?? string.Empty;
        var range = Range.Match(tag);
        Assert.True(range.Success, tag);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var row = sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='sato']").Filter(new() { HasText = "要件のヒアリング" });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Start']")).ToHaveTextAsync(range.Groups["start"].Value);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Finish']")).ToHaveTextAsync(range.Groups["finish"].Value);
        await Expect(row.Locator(".mussel-gantt-cell[data-col='Duration']")).ToHaveTextAsync("2日");
        await Expect(source).ToHaveCountAsync(0);
        await Expect(Ghost(sample)).ToHaveCountAsync(0);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task InTheTaskViewATaskDroppedOnTheLineGoesAfterTheRowAboveInItsGroup(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowTasksAsync(sample);
        var x = await TimelineXAsync(sample);
        var api = await SamplePage.RectAsync(sample.Row("api"));
        var name = await SamplePage.RectAsync(sample.Cell("api", "Name"));

        await LiftAsync(sample, Source(sample, "テストの準備"), x, (float)(api[1] + api[3] - 4));
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        await Expect(line).ToBeVisibleAsync();
        await Expect(line).Not.ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        var box = await SamplePage.RectAsync(line);
        Assert.Equal(api[1] + api[3], box[1] + (box[3] / 2), 1.0);
        Assert.Equal(name[0] + 20, box[0], 1.0);
        var shadow = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest"));
        Assert.Equal(api[1] + api[3], shadow[1] + (shadow[3] / 2), 1.0);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var ids = await IdsAsync(sample);
        var added = ids[Array.IndexOf(ids, "api") + 1];
        Assert.Equal("batch", ids[Array.IndexOf(ids, "api") + 2]);
        await Expect(sample.Cell(added, "Name")).ToHaveTextAsync("テストの準備");
        Assert.Equal(await sample.Row("api").GetAttributeAsync("aria-level"), await sample.Row(added).GetAttributeAsync("aria-level"));
        await Expect(sample.ActiveCell(added, "Name")).ToHaveCountAsync(1);
        await Expect(line).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheGhostFollowsThePointerHidesWhereTheTaskGoesAndFliesBackOnEscape()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var source = Source(sample, "外注作業");
        var from = await SamplePage.RectAsync(source);
        var heading = await SamplePage.RectAsync(page.Locator(".drop-heading"));
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        await RecordFlightsAsync(page);

        await LiftAsync(sample, source, X(heading), Y(heading));
        var ghost = Ghost(sample);
        await Expect(ghost).ToBeVisibleAsync();
        await Expect(ghost).ToHaveTextAsync("外注作業");
        await Expect(ghost).ToHaveCSSAsync("opacity", "0.8");
        await Expect(ghost).ToHaveCSSAsync("background-color", "rgb(235, 104, 52)");
        var box = await SamplePage.RectAsync(ghost);
        Assert.Equal(X(heading), box[0] + (box[2] / 2), 1.0);
        Assert.Equal(Y(heading), box[1] + (box[3] / 2), 1.0);

        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await Expect(ghost).ToBeHiddenAsync();
        Assert.Equal("#eb6834", await page.Locator(".mussel-gantt-ghost").EvaluateAsync<string>("e => e.style.getPropertyValue('--mussel-gantt-c')"));

        await page.Mouse.MoveAsync(X(person), Y(person), new() { Steps = 4 });
        await Expect(ghost).ToBeVisibleAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-placing"));

        await page.Keyboard.PressAsync("Escape");
        var flight = await page.EvaluateAsync<double[]>("() => window.flights.map((flight) => [...flight.keyframes[1].translate.split(' ').map(parseFloat), flight.options.duration]).flat()");
        Assert.Equal(3, flight.Length);
        Assert.Equal(X(from) - X(person), flight[0], 1.0);
        Assert.Equal(Y(from) - Y(person), flight[1], 1.0);
        Assert.Equal(200, flight[2]);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        await page.EvaluateAsync("() => window.flights[0].animation.finish()");
        await Expect(ghost).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task TheTotalRowShowsTheForbiddenCursorAndTakesNothingWhileAPersonTakesTheCopyCursor()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var source = Source(sample, "性能の調整");
        var x = await TimelineXAsync(sample);
        var total = await SamplePage.RectAsync(page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-total"));
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var count = await sample.Rows.CountAsync();
        await RecordFlightsAsync(page);

        await LiftAsync(sample, source, x, Y(total));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        Assert.Equal("not-allowed", await CursorAsync(page, x, Y(total)));
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        Assert.Equal("copy", await CursorAsync(page, x, Y(person)));
        await page.Mouse.MoveAsync(x, Y(total), new() { Steps = 4 });
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-placing"));
        await page.Mouse.UpAsync();

        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.flights.length"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-receiving"));
        Assert.Equal(count, await sample.Rows.CountAsync());
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ARefusedDropShowsTheReasonAndKeepsTheSource()
    {
        var sample = await OpenAsync("?refuse=true", "server");
        var source = Source(sample, "テストの準備");
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var count = await sample.Rows.CountAsync();

        await LiftAsync(sample, source, x, Y(person));
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルではドロップできません");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        Assert.Equal(count, await sample.Rows.CountAsync());
        await Expect(source).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ASourceOfZeroDaysBecomesAMilestoneOnTheDateOfItsPreview()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await ShowTasksAsync(sample);
        var x = await TimelineXAsync(sample);
        var check = await SamplePage.RectAsync(sample.Row("check"));

        await LiftAsync(sample, Source(sample, "社内の説明会"), x, (float)(check[1] + check[3] - 4));
        await Expect(sample.Page.Locator(".mussel-gantt-ghost.mussel-gantt-milestone .mussel-gantt-diamond")).ToHaveCountAsync(1);
        var tag = (await sample.Page.Locator(".mussel-gantt-tag").TextContentAsync() ?? string.Empty).Trim();
        Assert.DoesNotContain("–", tag, StringComparison.Ordinal);
        var version = await sample.VersionAsync();
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var ids = await IdsAsync(sample);
        var added = ids[Array.IndexOf(ids, "check") + 1];
        await Expect(sample.Cell(added, "Name")).ToHaveTextAsync("社内の説明会");
        await Expect(sample.Cell(added, "Duration")).ToHaveTextAsync("0日");
        await Expect(sample.Cell(added, "Start")).ToHaveTextAsync(tag);
        await Expect(sample.Bar(added).Locator(".mussel-gantt-diamond")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ATouchLiftsATaskOnlyAfterALongPress()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var (fromX, fromY) = ((double)X(box), (double)Y(box));

        await sample.TouchAsync("touchStart", (fromX, fromY));
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (fromX, fromY + (4 * i)));
        }

        await sample.Page.WaitForTimeoutAsync(600);
        Assert.False(await source.EvaluateAsync<bool>("e => e.hasAttribute('data-armed')"));
        Assert.Equal(0, await Ghost(sample).CountAsync());
        await sample.TouchAsync("touchEnd");

        await sample.TouchAsync("touchStart", (fromX, fromY));
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (fromX + ((x - fromX) * i / 10), fromY + ((Y(person) - fromY) * i / 10)));
        }

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        var version = await sample.VersionAsync();
        await sample.TouchAsync("touchEnd");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='suzuki']").Filter(new() { HasText = "要件のヒアリング" })).ToHaveCountAsync(1);
        await Expect(source).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATouchPressBlocksTheContextMenuEvenBeforeTheLongPressArmsTheSource()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");

        var blocked = await source.EvaluateAsync<bool[]>(
            """
            async (e) => {
                const box = e.getBoundingClientRect();
                const at = { bubbles: true, cancelable: true, clientX: box.left + (box.width / 2), clientY: box.top + (box.height / 2) };
                const touch = { ...at, pointerId: 7, pointerType: 'touch', isPrimary: true, button: 0, buttons: 1 };
                const menu = () => !e.dispatchEvent(new MouseEvent('contextmenu', at));
                e.dispatchEvent(new PointerEvent('pointerdown', touch));
                const early = [e.hasAttribute('data-armed'), menu()];
                await new Promise((resolve) => setTimeout(resolve, 600));
                const late = [e.hasAttribute('data-armed'), menu()];
                e.dispatchEvent(new PointerEvent('pointerup', { ...touch, buttons: 0 }));
                return [...early, ...late, menu()];
            }
            """);

        bool[] expected = [false, true, true, true, false];
        Assert.Equal(expected, blocked);
    }

    [Fact]
    public async Task APenLiftsATaskAtOnceAndKeepsItsTouchMovesFromScrollingWhilePressed()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);
        const string scrolls = "e => e.dispatchEvent(new TouchEvent('touchmove', { bubbles: true, cancelable: true }))";

        await PenAsync(session, "mousePressed", X(box), Y(box), 1);
        Assert.False(await source.EvaluateAsync<bool>(scrolls));
        await PenAsync(session, "mouseReleased", X(box), Y(box), 0);
        Assert.True(await source.EvaluateAsync<bool>(scrolls));

        await PenAsync(session, "mousePressed", X(box), Y(box), 1);
        for (var i = 1; i <= 10; i++)
        {
            await PenAsync(session, "mouseMoved", X(box) + ((x - X(box)) * i / 10), Y(box) + ((Y(person) - Y(box)) * i / 10), 1);
        }

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        var version = await sample.VersionAsync();
        await PenAsync(session, "mouseReleased", x, Y(person), 0);
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row[data-resource='suzuki']").Filter(new() { HasText = "要件のヒアリング" })).ToHaveCountAsync(1);
        await Expect(source).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task APenOverATaskTurnsPanningOffThereUntilItLeavesAndAMouseDoesNot()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var source = Source(sample, "要件のヒアリング");
        var box = await SamplePage.RectAsync(source);
        var x = await TimelineXAsync(sample);
        var person = await SamplePage.RectAsync(Person(sample, "suzuki"));
        var session = await sample.Page.Context.NewCDPSessionAsync(sample.Page);
        const string pans = "e => getComputedStyle(e).touchAction";

        await sample.Page.Mouse.MoveAsync(X(box), Y(box));
        var mouse = await source.EvaluateAsync<string>(pans);
        await PenAsync(session, "mouseMoved", X(box), Y(box), 0);
        var pen = await source.EvaluateAsync<string>(pans);
        await PenAsync(session, "mouseMoved", x, Y(person), 0);

        Assert.Equal("auto", mouse);
        Assert.Equal("none", pen);
        Assert.Equal("auto", await source.EvaluateAsync<string>(pans));
    }

    [Fact]
    public async Task TheTimelineScrollsForATaskOnlyAfterItHasBeenAwayFromTheEdges()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        var edge = await page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth - 6; }");
        var above = (float)((await SamplePage.RectAsync(sample.Root))[1] - 10);
        var before = (await sample.ScrollAsync())[0];

        await LiftAsync(sample, Source(sample, "性能の調整"), X(person), above);
        await page.Mouse.MoveAsync(edge, above, new() { Steps = 4 });
        await page.Mouse.MoveAsync(edge, Y(person), new() { Steps = 10 });
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);

        await page.Mouse.MoveAsync(x, Y(person), new() { Steps = 4 });
        await page.Mouse.MoveAsync(edge, Y(person), new() { Steps = 4 });
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(Source(sample, "性能の調整")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task ATaskTakenOverTheTableAndBackScrollsTheTimelineOnlyOnceItMovesTowardTheEdge()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var page = sample.Page;
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0] + 300, scroll[1]);
        await sample.WaitForWindowAsync();
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var x = await TimelineXAsync(sample);
        var left = await page.EvaluateAsync<float>("() => document.querySelector('.mussel-gantt-splitter').getBoundingClientRect().right");

        await LiftAsync(sample, Source(sample, "性能の調整"), x, Y(person));
        await page.Mouse.MoveAsync(left - 60, Y(person), new() { Steps = 4 });
        var before = (await sample.ScrollAsync())[0];
        Assert.True(before > 100);
        await page.Mouse.MoveAsync(left + 20, Y(person));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);

        await page.Mouse.MoveAsync(left + 14, Y(person));
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft < left", before);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task ATouchedTaskNearAnEdgeScrollsTheTimelineOnlyOnceTheFingerMovesTowardTheEdge()
    {
        var sample = await OpenAsync(string.Empty, "server", true);
        var page = sample.Page;
        var source = Source(sample, "性能の調整");
        var box = await SamplePage.RectAsync(source);
        var person = await SamplePage.RectAsync(Person(sample, "aoki"));
        var right = await page.EvaluateAsync<double>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return s.getBoundingClientRect().left + s.clientWidth; }");
        var above = (await SamplePage.RectAsync(sample.Root))[1] - 10;
        (double X, double Y) from = (X(box), Y(box));
        (double X, double Y) near = (right - 20, Y(person));
        var before = (await sample.ScrollAsync())[0];

        await sample.TouchAsync("touchStart", from);
        await Expect(source).ToHaveAttributeAsync("data-armed", string.Empty);
        await SlideAsync(sample, from, (from.X, above));
        await SlideAsync(sample, (from.X, above), (near.X, above));
        await SlideAsync(sample, (near.X, above), near);
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);

        await sample.TouchAsync("touchMove", (near.X + 6, near.Y));
        await page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);

        await sample.TouchAsync("touchMove", (near.X + 12, near.Y));
        await page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await sample.TouchAsync("touchCancel");
        await Expect(page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
    }

    private static async Task SlideAsync(SamplePage sample, (double X, double Y) from, (double X, double Y) to)
    {
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (from.X + ((to.X - from.X) * i / 10), from.Y + ((to.Y - from.Y) * i / 10))).ConfigureAwait(true);
            await sample.Page.WaitForTimeoutAsync(16).ConfigureAwait(true);
        }
    }

    private static ILocator Source(SamplePage sample, string name) =>
        sample.Page.Locator(".mussel-gantt-drag-source").Filter(new() { HasText = name });

    private static ILocator Ghost(SamplePage sample) => sample.Page.Locator(".mussel-gantt-drag-ghost");

    private static ILocator Person(SamplePage sample, string resource) =>
        sample.Page.Locator($".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource[data-resource='{resource}']");

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private static Task<float> TimelineXAsync(SamplePage sample) =>
        sample.Page.EvaluateAsync<float>("() => { const s = document.querySelector('.mussel-gantt-scroller'); const left = document.querySelector('.mussel-gantt-splitter').getBoundingClientRect().right; return (left + s.getBoundingClientRect().left + s.clientWidth) / 2; }");

    private static Task<string> CursorAsync(IPage page, float x, float y) =>
        page.EvaluateAsync<string>("([x, y]) => getComputedStyle(document.elementFromPoint(x, y)).cursor", new double[] { x, y });

    private static async Task ShowTasksAsync(SamplePage sample)
    {
        await sample.Page.Locator("[data-action=view-mode]").GetByText("タスク", new() { Exact = true }).ClickAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static async Task LiftAsync(SamplePage sample, ILocator source, float x, float y)
    {
        var box = await SamplePage.RectAsync(source).ConfigureAwait(true);
        await sample.Mouse.MoveAsync(X(box), Y(box)).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync(x, y, new() { Steps = 10 }).ConfigureAwait(true);
    }

    private static async Task RecordFlightsAsync(IPage page) =>
        await page.EvaluateAsync(
            """
            () => {
                const animate = Element.prototype.animate;
                window.flights = [];
                Element.prototype.animate = function (keyframes, options) {
                    const animation = animate.call(this, keyframes, options);
                    if (this.classList.contains('mussel-gantt-drag-ghost')) {
                        animation.pause();
                        window.flights.push({ keyframes, options, animation });
                    }
                    return animation;
                };
            }
            """).ConfigureAwait(true);

    private static async Task PenAsync(ICDPSession session, string type, double x, double y, int buttons) =>
        await session.SendAsync("Input.dispatchMouseEvent", new Dictionary<string, object> { ["type"] = type, ["x"] = x, ["y"] = y, ["button"] = "left", ["buttons"] = buttons, ["clickCount"] = 1, ["pointerType"] = "pen" }).ConfigureAwait(true);

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string query, string mode, bool touch = false) =>
        opened = await app.OpenAsync($"drop{query}", ForcedMode ?? mode, touch).ConfigureAwait(true);
}
