namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class ReorderE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task DraggingTheNumberOfASelectedRowMovesEverySelectedRowAndUndoPutsThemBack(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode, false);
        var before = await IdsAsync(sample);
        await sample.Cell("survey", "Number").ClickAsync();
        await sample.Keyboard.DownAsync("Control");
        await sample.Cell("api", "Number").ClickAsync();
        await sample.Keyboard.UpAsync("Control");
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("api", "Number"));
        var data = await SamplePage.RectAsync(sample.Row("data"));
        var name = await SamplePage.RectAsync(sample.Cell("data", "Name"));
        var version = await sample.VersionAsync();

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(data[1] + data[3] - 4));

        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        await Expect(line.Locator(".mussel-gantt-reorder-count")).ToHaveTextAsync("2");
        await Expect(line).Not.ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        await Expect(sample.Page.Locator(".mussel-gantt-indicators")).ToBeVisibleAsync();
        var box = await SamplePage.RectAsync(line);
        Assert.Equal(data[1] + data[3], box[1] + (box[3] / 2), 1.0);
        Assert.Equal(name[0] + 20, box[0], 1.0);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        List<string> expected = [.. before];
        expected.Remove("survey");
        expected.Remove("api");
        expected.InsertRange(expected.IndexOf("data") + 1, ["survey", "api"]);
        Assert.Equal(expected, await IdsAsync(sample));
        await Expect(sample.Row("survey")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Row("api")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));

        version = await sample.VersionAsync();
        await sample.Keyboard.PressAsync("Control+z");
        await sample.WaitForSettledAsync(version);

        Assert.Equal(before, await IdsAsync(sample));

        foreach (var key in new[] { "Control", "Shift" })
        {
            await sample.Cell("survey", "Number").ClickAsync();
            await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
            from = await SamplePage.RectAsync(sample.Cell("survey", "Number"));
            await sample.Keyboard.DownAsync(key);
            await sample.Mouse.MoveAsync(X(from), Y(from));
            await sample.Mouse.DownAsync();
            await sample.Mouse.MoveAsync(X(from), (float)(data[1] + data[3] - 4), new() { Steps = 10 });
            await Expect(line).ToHaveCountAsync(0);
            await sample.Mouse.UpAsync();
            await sample.Keyboard.UpAsync(key);
        }

        Assert.Equal(before, await IdsAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RowsDoNotDropInsideTheMovedGroupOrWhereTheAppRefuses(string mode)
    {
        var sample = await OpenAsync("?refuse=true&commit=wait", mode, false);
        var before = await IdsAsync(sample);
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        await sample.Cell("plan", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("plan", "Number"));
        var needs = await SamplePage.RectAsync(sample.Row("needs"));

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(needs[1] + needs[3] - 4), new() { Steps = 10 });

        await Expect(line).ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        var tag = sample.Page.Locator(".mussel-gantt-tag.mussel-gantt-tag-bad");
        await Expect(tag).ToBeVisibleAsync();
        var reason = await tag.TextContentAsync();
        Assert.False(String.IsNullOrEmpty(reason));
        await sample.Mouse.UpAsync();

        await Expect(sample.Reason).ToHaveTextAsync(reason);
        await Expect(line).ToHaveCountAsync(0);
        Assert.Equal(before, await IdsAsync(sample));

        await sample.Cell("api", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        from = await SamplePage.RectAsync(sample.Cell("api", "Number"));
        var data = await SamplePage.RectAsync(sample.Row("data"));
        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(data[1] + data[3] - 4), new() { Steps = 10 });
        await Expect(line).Not.ToHaveClassAsync(new Regex("mussel-gantt-reorder-bad"));
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-reorder-line[data-pending]")).ToHaveCountAsync(1);
        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(line).ToHaveCountAsync(0);
        Assert.Equal(before, await IdsAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task OnTouchALongPressOnTheNumberOfASelectedRowDragsIt(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode, true);
        var before = await IdsAsync(sample);
        var from = await SamplePage.RectAsync(sample.Cell("fix", "Number"));
        var x = X(from);
        var y = Y(from);
        await sample.TouchAsync("touchStart", (x, y));
        await sample.TouchAsync("touchEnd");
        await Expect(sample.Row("fix")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var pages = await SamplePage.RectAsync(sample.Row("pages"));
        var version = await sample.VersionAsync();

        await sample.TouchAsync("touchStart", (x, y));
        await sample.Page.WaitForTimeoutAsync(500);
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (x, y + ((pages[1] + pages[3] - 4 - y) * i / 10)));
            await sample.Page.WaitForTimeoutAsync(16);
        }

        await Expect(sample.Page.Locator(".mussel-gantt-reorder-line")).ToBeVisibleAsync();
        await sample.TouchAsync("touchEnd");
        await sample.WaitForSettledAsync(version);

        List<string> expected = [.. before];
        expected.Remove("fix");
        expected.Insert(expected.IndexOf("pages") + 1, "fix");
        Assert.Equal(expected, await IdsAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingARowToTheBottomEdgeScrollsTheRowsAndEscapeCancels(string mode)
    {
        var sample = await OpenAsync("large", mode, false);
        var before = await IdsAsync(sample);
        await sample.Cell("p0g0t1", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("p0g0t1", "Number"));
        var scroller = await SamplePage.RectAsync(sample.Scroller);
        var scroll = await sample.ScrollAsync();
        Assert.True(scroll[0] > 100);

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(scroller[1] + scroll[3] - 10), new() { Steps = 10 });

        await sample.Page.WaitForFunctionAsync("top => document.querySelector('.mussel-gantt-scroller').scrollTop > top + 200", scroll[1]);
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Page.Locator(".mussel-gantt-reorder-line")).ToHaveCountAsync(0);
        Assert.Equal(scroll[0], (await sample.ScrollAsync())[0]);
        await sample.Mouse.UpAsync();
        await sample.Page.WaitForTimeoutAsync(300);
        await sample.ScrollToAsync(scroll[0], 0);
        await sample.WaitForWindowAsync();

        Assert.Equal(before, await IdsAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ScrollingWhileARowIsDraggedMovesTheDropPlaceWithTheRows(string mode)
    {
        var sample = await OpenAsync("large", mode, false);
        await sample.Cell("p0g0t1", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("p0g0t1", "Number"));
        var target = await SamplePage.RectAsync(sample.Row("p0g0t3"));
        var scroll = await sample.ScrollAsync();
        var height = await sample.NumberAsync("row-height");
        var version = await sample.VersionAsync();

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(target[1] + target[3] - 4), new() { Steps = 5 });
        await Expect(sample.Page.Locator(".mussel-gantt-reorder-line")).ToBeVisibleAsync();
        await sample.ScrollToAsync(scroll[0], scroll[1] + (3 * height));
        await sample.Page.WaitForTimeoutAsync(300);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var ids = await IdsAsync(sample);
        Assert.Equal(Array.IndexOf(ids, "p0g0t6") + 1, Array.IndexOf(ids, "p0g0t1"));
    }

    [Fact]
    public async Task ARowPressedNearTheTopEdgeScrollsTheRowsOnlyAfterItHasBeenAwayFromTheEdge()
    {
        var sample = await OpenAsync("large", "server", false);
        var height = await sample.NumberAsync("row-height");
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0], 20 * height);
        await sample.WaitForWindowAsync();
        var id = await sample.Page.EvaluateAsync<string>(
            """
            (height) => {
                const top = document.querySelector('.mussel-gantt-scroller').getBoundingClientRect().top + (2 * height);
                return [...document.querySelectorAll('.mussel-gantt-table .mussel-gantt-row[data-id]')]
                    .filter((row) => row.getBoundingClientRect().top >= top - 1)
                    .sort((a, b) => a.getBoundingClientRect().top - b.getBoundingClientRect().top)[0].dataset.id;
            }
            """,
            height);
        await sample.Cell(id, "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell(id, "Number"));
        var before = (await sample.ScrollAsync())[1];

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), Y(from) + (float)(4 * height), new() { Steps = 20 });
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[1]);

        await sample.Mouse.MoveAsync(X(from), Y(from), new() { Steps = 4 });
        await sample.Page.WaitForFunctionAsync("top => document.querySelector('.mussel-gantt-scroller').scrollTop < top", before);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string path, string mode, bool touch) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode, touch).ConfigureAwait(true);
}
