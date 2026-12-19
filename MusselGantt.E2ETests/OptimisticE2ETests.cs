namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class OptimisticE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheDelayOfALateTaskStaysTheTooltipOfItsProgressCellAfterThePointerPassesOverIt(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ShowColumnsAsync(true);
        var cell = sample.Cell("data", "Progress");
        await Expect(cell).ToHaveClassAsync(new Regex("mussel-gantt-late"));
        var title = await cell.GetAttributeAsync("title");
        Assert.False(String.IsNullOrEmpty(title));

        await cell.HoverAsync();
        await sample.Cell("pages", "Progress").HoverAsync();
        await cell.HoverAsync();

        await Expect(cell).ToHaveAttributeAsync("title", title);
        var version = await sample.VersionAsync();
        await sample.Cell("pages", "Progress").ClickAsync();
        await sample.Keyboard.TypeAsync("20");
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);
        await Expect(cell).ToHaveAttributeAsync("title", title);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarAwayAndBackBeforeReleasingLeavesNothingBehind(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var start = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var version = await sample.VersionAsync();
        var shape = await sample.ShapeAsync("fix");

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(3 * width), Y(shape), new() { Steps = 10 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await Expect(sample.Bar("fix")).ToHaveClassAsync(new Regex("mussel-gantt-dragging"));
        await sample.Mouse.MoveAsync(X(shape), Y(shape), new() { Steps = 10 });
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-dragging-root"));
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(version, await sample.VersionAsync());
        Assert.Equal(start, await sample.DayAsync("fix", "start"));
        Assert.Equal(shape, await sample.ShapeAsync("fix"), Near);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnEarlierStartHeldAtTheConstraintDateLeavesTheBarWhereItWasWhenTheAnswerComesLate(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("api");
        var start = await sample.DayAsync("api", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("api");
        var row = await sample.Row("api").InnerTextAsync();
        var version = await sample.VersionAsync();
        await HoldAnswersAsync(sample, "CommitTaskAsync");

        await sample.DragAsync(X(shape), Y(shape), X(shape) - (3 * width), Y(shape));

        await sample.Page.WaitForFunctionAsync("() => window.held.length === 1");
        await sample.Page.WaitForTimeoutAsync(300);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await Expect(sample.Bar("api")).ToHaveClassAsync(new Regex("mussel-gantt-dragging"));
        await sample.Page.EvaluateAsync("() => window.held.shift()()");

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        Assert.Equal(start, await sample.DayAsync("api", "start"));
        Assert.Equal(shape, await sample.ShapeAsync("api"), Near);
        Assert.Equal(row, await sample.Row("api").InnerTextAsync());
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ARefusalThatAnswersLateBringsTheBarBack(string mode)
    {
        var sample = await OpenAsync("?refuse=true", mode);
        await sample.RevealAsync("fix");
        var start = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var version = await sample.VersionAsync();
        var shape = await sample.ShapeAsync("fix");
        await HoldAnswersAsync(sample, "CommitTaskAsync");

        await sample.DragAsync(X(shape), Y(shape), X(shape) + (3 * width), Y(shape));

        await sample.Page.WaitForFunctionAsync("() => window.held.length === 1");
        await sample.Page.WaitForTimeoutAsync(300);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        await sample.Page.EvaluateAsync("() => window.held.shift()()");

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        Assert.Equal(version, await sample.VersionAsync());
        Assert.Equal(start, await sample.DayAsync("fix", "start"));
        Assert.Equal(shape, await sample.ShapeAsync("fix"), Near);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DroppingARowWhereItAlreadyIsTakesTheLineAwayAndKeepsTheOrder(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var before = await IdsAsync(sample);
        await sample.Cell("api", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        var from = await SamplePage.RectAsync(sample.Cell("api", "Number"));
        var version = await sample.VersionAsync();
        await HoldAnswersAsync(sample, "CommitReorderAsync");

        await sample.Mouse.MoveAsync(X(from), Y(from));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(from), (float)(from[1] + (from[3] * 3)), new() { Steps = 5 });
        await sample.Mouse.MoveAsync(X(from), (float)(from[1] + 3), new() { Steps = 5 });
        var line = sample.Page.Locator(".mussel-gantt-reorder-line");
        await Expect(line).ToHaveCountAsync(1);
        await sample.Mouse.UpAsync();

        await sample.Page.WaitForFunctionAsync("() => window.held.length === 1");
        await Expect(line).ToHaveCountAsync(1);
        await sample.Page.EvaluateAsync("() => window.held.shift()()");

        await Expect(line).ToHaveCountAsync(0);
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-dragging-root"));
        Assert.Equal(version, await sample.VersionAsync());
        Assert.Equal(before, await IdsAsync(sample));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CopyingAValueOntoTheSameValueTakesTheFillAwayAndSelectsTheFilledCellsWhenTheAnswerComesLate(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ShowColumnsAsync(true);
        var text = await sample.Cell("needs", "Progress").TextContentAsync();
        Assert.Equal(text, await sample.Cell("survey", "Progress").TextContentAsync());
        await sample.Cell("needs", "Progress").ClickAsync();
        var handle = sample.Page.Locator(".mussel-gantt-fill-handle");
        await Expect(handle).ToBeVisibleAsync();
        var from = await SamplePage.RectAsync(handle);
        var to = await SamplePage.RectAsync(sample.Cell("survey", "Progress"));
        await HoldAnswersAsync(sample, "FillAsync");

        await sample.Keyboard.DownAsync("Control");
        await sample.DragAsync(X(from), Y(from), X(from), Y(to));
        await sample.Keyboard.UpAsync("Control");

        await sample.Page.WaitForFunctionAsync("() => window.held.length === 1");
        await Expect(sample.Page.Locator(".mussel-gantt-fill-range")).ToHaveCountAsync(0);
        await sample.Page.EvaluateAsync("() => window.held.shift()()");

        await Expect(sample.Row("survey").Locator(".mussel-gantt-cell.mussel-gantt-range[data-col='Progress']")).ToHaveCountAsync(1);
        await Expect(sample.Scroller).Not.ToHaveAttributeAsync("style", new Regex("--mussel-gantt-fill-space"));
        await Expect(sample.Cell("needs", "Progress")).ToHaveTextAsync(text!);
        await Expect(sample.Cell("survey", "Progress")).ToHaveTextAsync(text!);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheMoveCursorOfASelectedRowStaysWhenTheAppChangesTheClassOfTheView(string mode)
    {
        var sample = await OpenAsync("colors", mode);
        await sample.Cell("api", "Number").ClickAsync();
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await Expect(sample.Cell("api", "Number")).ToHaveCSSAsync("cursor", "move");

        await sample.Page.Locator("input[data-action=state-styles]").CheckAsync();

        await Expect(sample.Root).ToHaveClassAsync(new Regex("state-styles"));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await Expect(sample.Cell("api", "Number")).ToHaveCSSAsync("cursor", "move");
    }

    private static async Task HoldAnswersAsync(SamplePage sample, string name) =>
        await sample.Page.EvaluateAsync(
            """
            name => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.held = [];
                proto.invokeMethodAsync = function (method, ...args) {
                    const sent = invoke.call(this, method, ...args);
                    if (method !== name) {
                        return sent;
                    }

                    return new Promise((resolve, reject) => window.held.push(() => sent.then(resolve, reject)));
                };
            }
            """,
            name).ConfigureAwait(true);

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private static bool Near(double expected, double actual) => Math.Abs(expected - actual) < 1;

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
