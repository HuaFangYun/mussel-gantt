namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class FillE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheHandleContinuesTheNumberAndCtrlCopiesIt(string mode)
    {
        var sample = await OpenAsync(mode);
        await RenameAsync(sample, "pages", "作業 1");

        await sample.Cell("pages", "Name").ClickAsync();
        await DragHandleAsync(sample, await CenterAsync(sample.Cell("join", "Name")));

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("作業 2");
        await Expect(sample.Cell("join", "Name")).ToHaveTextAsync("作業 3");
        await Expect(sample.Row("join").Locator(".mussel-gantt-cell.mussel-gantt-range[data-col='Name']")).ToHaveCountAsync(1);
        await sample.Cell("pages", "Name").ClickAsync();
        await sample.Keyboard.DownAsync("Control");
        await DragHandleAsync(sample, await CenterAsync(sample.Cell("join", "Name")));
        await sample.Keyboard.UpAsync("Control");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("作業 1");
        await Expect(sample.Cell("join", "Name")).ToHaveTextAsync("作業 1");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task EscapeAndDroppingOnTheSourceLeaveTheCellsAlone(string mode)
    {
        var sample = await OpenAsync(mode);
        var frame = sample.Page.Locator(".mussel-gantt-fill-range");
        await sample.Cell("pages", "Name").ClickAsync();
        var (x, y) = await HandleAsync(sample);
        var target = await CenterAsync(sample.Cell("join", "Name"));
        var version = await sample.VersionAsync();

        await sample.Mouse.MoveAsync((float)x, (float)y);
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)x, (float)target, new() { Steps = 5 });
        await Expect(frame).ToBeVisibleAsync();
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
        await Expect(frame).ToHaveCountAsync(0);
        await sample.DragAsync(x, y, x, y - 10, 3);
        await sample.Page.WaitForTimeoutAsync(300);

        Assert.Equal(version, await sample.VersionAsync());
        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API 作成");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingBelowTheLastRowAddsTasksInOneStep(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.ScrollToAsync(0, 100_000);
        await sample.WaitForWindowAsync();
        await RenameAsync(sample, "launch", "確認 1");

        await sample.Cell("launch", "Name").ClickAsync();
        var empty = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-new"));
        await DragHandleAsync(sample, empty[1] + (empty[3] / 2) + await sample.NumberAsync("row-height"));

        await Expect(sample.Rows.Filter(new() { HasText = "確認 2" })).ToHaveCountAsync(1);
        await Expect(sample.Rows.Filter(new() { HasText = "確認 3" })).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Control+z");
        await Expect(sample.Rows.Filter(new() { HasText = "確認 2" })).ToHaveCountAsync(0);
        await Expect(sample.Cell("launch", "Name")).ToHaveTextAsync("確認 1");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AFingerDragsTheLargerHandle(string mode)
    {
        var sample = opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, true);
        var cell = await SamplePage.RectAsync(sample.Cell("pages", "Duration"));
        var duration = await sample.Cell("pages", "Duration").TextContentAsync() ?? string.Empty;
        var handle = sample.Page.Locator(".mussel-gantt-fill-handle");

        await sample.TouchAsync("touchStart", (cell[0] + (cell[2] / 2), cell[1] + (cell[3] / 2)));
        await sample.TouchAsync("touchEnd");
        await Expect(handle).ToHaveClassAsync(new Regex("mussel-gantt-fill-touch"));
        var (x, y) = await HandleAsync(sample);
        var version = await sample.VersionAsync();

        Assert.NotEqual(duration, await sample.Cell("join", "Duration").TextContentAsync());
        await sample.SwipeAsync(x, y, x, await CenterAsync(sample.Cell("join", "Duration")));
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("join", "Duration")).ToHaveTextAsync(duration);
    }

    private static async Task RenameAsync(SamplePage sample, string id, string name)
    {
        await sample.Cell(id, "Name").ClickAsync().ConfigureAwait(true);
        await sample.Keyboard.InsertTextAsync(name).ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Enter").ConfigureAwait(true);
        await Expect(sample.Cell(id, "Name")).ToHaveTextAsync(name).ConfigureAwait(true);
    }

    private static async Task<double> CenterAsync(ILocator target)
    {
        var rect = await SamplePage.RectAsync(target).ConfigureAwait(true);
        return rect[1] + (rect[3] / 2);
    }

    private static async Task<(double X, double Y)> HandleAsync(SamplePage sample)
    {
        var handle = sample.Page.Locator(".mussel-gantt-fill-handle");
        await Expect(handle).ToBeVisibleAsync().ConfigureAwait(true);
        var rect = await SamplePage.RectAsync(handle).ConfigureAwait(true);
        return (rect[0] + (rect[2] / 2), rect[1] + (rect[3] / 2));
    }

    private static async Task DragHandleAsync(SamplePage sample, double toY)
    {
        var (x, y) = await HandleAsync(sample).ConfigureAwait(true);
        var version = await sample.VersionAsync().ConfigureAwait(true);
        await sample.DragAsync(x, y, x, toY).ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode).ConfigureAwait(true);
}
