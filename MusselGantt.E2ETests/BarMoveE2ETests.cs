namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class BarMoveE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task DraggingASelectedBarMovesEverySelectedBarAndShowsTheirShadows(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var fix = await sample.DayAsync("fix", "start");
        var prepare = await sample.DayAsync("prepare", "start");
        var width = await sample.NumberAsync("day-width");
        var version = await SelectAsync(sample, "fix", "prepare");
        var shape = await sample.ShapeAsync("fix");

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(5 * width), Y(shape), new() { Steps = 10 });

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(2);
        await Expect(sample.Page.Locator(".mussel-gantt-tag-count")).ToHaveTextAsync("2");
        var shadow = await SamplePage.RectAsync(Shadow(sample, "prepare"));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var moved = NextWorkingDay(fix + 5);
        Assert.Equal(moved, await sample.DayAsync("fix", "start"));
        Assert.Equal(WorkingDays(fix, moved), WorkingDays(prepare, await sample.DayAsync("prepare", "start")));
        Assert.Equal(shadow, await sample.ShapeAsync("prepare"), Near);
        await Expect(sample.Bar("prepare")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingAGroupBarShowsTheShadowsOfItsSubtasks(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("test");
        var accept = await sample.DayAsync("accept", "start");
        var fix = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("test");
        var version = await sample.VersionAsync();

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(3 * width), Y(shape), new() { Steps = 10 });

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(3);
        await Expect(sample.Page.Locator(".mussel-gantt-tag-count")).ToHaveCountAsync(0);
        var shadow = await SamplePage.RectAsync(Shadow(sample, "fix"));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        var steps = WorkingDays(accept, await sample.DayAsync("accept", "start"));
        Assert.True(steps > 0);
        Assert.Equal(steps, WorkingDays(fix, await sample.DayAsync("fix", "start")));
        Assert.Equal(shadow, await sample.ShapeAsync("fix"), Near);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task WaitModeMarksEveryShadowAndARefusalBringsEveryBarBack(string mode)
    {
        var sample = await OpenAsync("?commit=wait&refuse=true", mode);
        await sample.RevealAsync("fix");
        var fix = await sample.DayAsync("fix", "start");
        var prepare = await sample.DayAsync("prepare", "start");
        var width = await sample.NumberAsync("day-width");
        await SelectAsync(sample, "fix", "prepare");
        var shape = await sample.ShapeAsync("fix");

        await sample.DragAsync(X(shape), Y(shape), X(shape) + (5 * width), Y(shape));

        await Expect(sample.Page.Locator(".mussel-gantt-ghost[data-pending]")).ToHaveCountAsync(2);
        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        Assert.Equal(fix, await sample.DayAsync("fix", "start"));
        Assert.Equal(prepare, await sample.DayAsync("prepare", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task EscapeTakesBackEveryShadow(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var prepare = await sample.DayAsync("prepare", "start");
        var width = await sample.NumberAsync("day-width");
        await SelectAsync(sample, "fix", "prepare");
        var shape = await sample.ShapeAsync("fix");

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(5 * width), Y(shape), new() { Steps = 10 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(2);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-dragging")).ToHaveCountAsync(0);
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(prepare, await sample.DayAsync("prepare", "start"));
    }

    [Fact]
    public async Task ABarDraggedFromInsideTheTimelineToTheRightEdgeScrollsIt()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.RevealAsync("fix");
        var shape = await sample.ShapeAsync("fix");
        var scroller = await SamplePage.RectAsync(sample.Scroller);
        var scroll = await sample.ScrollAsync();

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync((float)(scroller[0] + scroll[2] - 10), Y(shape), new() { Steps = 4 });

        await sample.Page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", scroll[0]);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    public async Task ABarPressedNearTheLeftEdgeAndDraggedRightKeepsTheTimelineStill(int steps)
    {
        var sample = await OpenAsync(string.Empty, "server");
        var shape = await sample.NearAnEdgeAsync("fix", false);
        var start = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var before = (await sample.ScrollAsync())[0];
        var version = await sample.VersionAsync();

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(4 * width), Y(shape), new() { Steps = steps });
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(NextWorkingDay(start + 4), await sample.DayAsync("fix", "start"));
    }

    [Fact]
    public async Task ABarPressedNearTheRightEdgeScrollsTheTimelineOnceItMovesTowardTheEdge()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var shape = await sample.NearAnEdgeAsync("fix", true);
        var before = (await sample.ScrollAsync())[0];

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + 6, Y(shape));

        await sample.Page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Mouse.UpAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ABarDraggedWhileTheWheelScrollsTheTimelineStaysUnderThePointerAndLandsThere(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.RevealAsync("fix");
        var start = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("fix");
        var version = await sample.VersionAsync();
        var x = X(shape) + (float)(3 * width);

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x, Y(shape), new() { Steps = 10 });
        await Expect(Shadow(sample, "fix")).ToHaveCountAsync(1);
        var before = (await sample.ScrollAsync())[0];
        await sample.Mouse.WheelAsync((float)(4 * width), 0);
        await sample.Page.WaitForFunctionAsync("([left, by]) => document.querySelector('.mussel-gantt-scroller').scrollLeft >= left + by - 0.5", new[] { before, 4 * width });
        await sample.Page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        var ghost = await SamplePage.RectAsync(Shadow(sample, "fix"));
        Assert.InRange(x, ghost[0], ghost[0] + ghost[2]);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(NextWorkingDay(start + 7), await sample.DayAsync("fix", "start"));
    }

    [Fact]
    public async Task ABarDraggedWhileThePageScrollsLandsUnderThePointer()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.RevealAsync("fix");
        await sample.Page.EvaluateAsync("() => { const spacer = document.createElement('div'); spacer.style.width = '10000px'; spacer.style.height = '1px'; document.body.appendChild(spacer); }");
        var start = await sample.DayAsync("fix", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("fix");
        var version = await sample.VersionAsync();
        var x = X(shape) + (float)(3 * width);

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(x, Y(shape), new() { Steps = 10 });
        await Expect(Shadow(sample, "fix")).ToHaveCountAsync(1);
        await sample.Page.EvaluateAsync("by => window.scrollBy(by, 0)", 4 * width);
        await sample.Page.WaitForFunctionAsync("by => window.scrollX >= by - 0.5", 4 * width);
        await sample.Page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        var ghost = await SamplePage.RectAsync(Shadow(sample, "fix"));
        Assert.InRange(x, ghost[0], ghost[0] + ghost[2]);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(NextWorkingDay(start + 7), await sample.DayAsync("fix", "start"));
    }

    private static async Task<long> SelectAsync(SamplePage sample, string first, string second)
    {
        var a = await sample.ShapeAsync(first).ConfigureAwait(true);
        var b = await sample.ShapeAsync(second).ConfigureAwait(true);
        await sample.Mouse.ClickAsync(X(a), Y(a)).ConfigureAwait(true);
        await sample.Keyboard.DownAsync("Control").ConfigureAwait(true);
        await sample.Mouse.ClickAsync(X(b), Y(b)).ConfigureAwait(true);
        await sample.Keyboard.UpAsync("Control").ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-task.mussel-gantt-selected")).ToHaveCountAsync(2).ConfigureAwait(true);
        return await sample.VersionAsync().ConfigureAwait(true);
    }

    private static ILocator Shadow(SamplePage sample, string id) =>
        sample.Page.Locator($".mussel-gantt-ghost[data-id='{id}']").Locator(".mussel-gantt-rest, .mussel-gantt-diamond").First;

    private static bool Near(double expected, double actual) => Math.Abs(expected - actual) < 1;

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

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

    private static int WorkingDays(int from, int to) =>
        Math.Sign(to - from) * Enumerable.Range(Math.Min(from, to), Math.Abs(to - from)).Count(static x => DateOnly.FromDayNumber(x).DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
