namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class HoursE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheHoursPageOpensAtTheHourPrecisionWithTheLunchBreakTheLagAndTheNightShift(string mode)
    {
        var sample = await OpenAsync(mode);
        var hour = await sample.NumberAsync("day-width") / 24;

        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("3時間");
        Assert.Equal(["11:00", "15:00"], await TimesAsync(sample, "move"));
        Assert.Equal(4 * hour, (await sample.ShapeAsync("move"))[2], 0.5);
        await Expect(sample.Cell("verify", "Predecessors")).ToHaveTextAsync("4FS+1時間");
        Assert.Equal(["16:00", "18:00"], await TimesAsync(sample, "verify"));
        Assert.Equal(["22:00", "2:00"], await TimesAsync(sample, "night"));
        Assert.Equal(["9:00", "10:00"], await TimesAsync(sample, "report"));
        Assert.Contains("12", await sample.LowerLabels.AllTextContentsAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarSnapsToTheHourOnItsOwnCalendarAndAStartInTheLunchBreakMovesToTheAfternoon(string mode)
    {
        var sample = await OpenAsync(mode);
        var hour = await sample.NumberAsync("day-width") / 24;

        await MoveAsync(sample, "night", 1.6 * hour);
        Assert.Equal(["0:00", "4:00"], await TimesAsync(sample, "night"));

        await MoveAsync(sample, "move", hour);
        Assert.Equal(["13:00", "16:00"], await TimesAsync(sample, "move"));
        Assert.Equal("17:00", (await TimesAsync(sample, "verify"))[0]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TypingATimeMovesTheTaskAndTheNightShiftCountsOnItsOwnCalendar(string mode)
    {
        var sample = await OpenAsync(mode);

        await TypeAsync(sample, "report", "13:30");
        Assert.Equal(["13:30", "14:30"], await TimesAsync(sample, "report"));

        await TypeAsync(sample, "night", "23:00");
        Assert.Equal(["23:00", "3:00"], await TimesAsync(sample, "night"));
        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task GoingBackToTheDayPrecisionKeepsTheDayAtTheLeftEdge(string mode)
    {
        var sample = await OpenAsync(mode);
        var scroll = await sample.ScrollAsync();
        var width = await sample.NumberAsync("day-width");
        var origin = await sample.NumberAsync("origin");
        var left = scroll[0] + (2.5 * width);
        await sample.ScrollToAsync(left, scroll[1]);
        await sample.WaitForWindowAsync();
        await sample.Page.WaitForTimeoutAsync(600);
        var day = origin + Math.Floor(left / width);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Root).ToHaveAttributeAsync("data-day-width", "64");
        await sample.Page.WaitForFunctionAsync(
            "day => { const root = document.querySelector('.mussel-gantt'); const s = root.querySelector('.mussel-gantt-scroller'); return Number(root.dataset.origin) + Math.floor(s.scrollLeft / Number(root.dataset.dayWidth)) === day; }",
            day,
            new() { Timeout = 10_000 });
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AtTheDayPrecisionTheDragTagShowsTheTimeOfTheBarInTheUnitOfTheView(string mode)
    {
        var sample = await OpenAsync(mode, "hours?precision=day&unit=hours");
        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
        await ExpectTagAsync(sample, "night", "4時間");

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("0.5日");
        await ExpectTagAsync(sample, "night", "0.5日");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AtTheDayPrecisionTheDragTagOfABarWithinOneDayShowsItsDayAsStartAndFinishWithItsTime(string mode)
    {
        var sample = await OpenAsync(mode, "hours?precision=day&unit=hours");
        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("3時間");
        await ExpectTagAsync(sample, "move", "3時間", true);

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/hours?precision=day')");

        await Expect(sample.Cell("move", "Duration")).ToHaveTextAsync("0.38日");
        await ExpectTagAsync(sample, "move", "0.38日", true);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RightAfterLoadingTheDragTagCountsTheBarOnItsOwnCalendar(string mode)
    {
        var sample = opened = await app.OpenBlankAsync();
        await sample.Page.AddInitScriptAsync(
            """
            const parse = JSON.parse;
            JSON.parse = function (text, reviver) {
                const value = parse.call(this, text, reviver);
                const calendars = (Array.isArray(value) && (value.length === 1)) ? value[0] : null;
                if (calendars && (typeof calendars === 'object') && (Object.keys(calendars).length > 0) && Object.values(calendars).every(x => Array.isArray(x?.weekTimes))) {
                    return [{}];
                }

                return value;
            };
            """);
        await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/{ForcedMode ?? mode}?redirect={Uri.EscapeDataString("/hours?precision=day&unit=hours")}");
        await sample.WaitForGanttAsync();

        await Expect(sample.Cell("night", "Duration")).ToHaveTextAsync("4時間");
        await ExpectTagAsync(sample, "night", "4時間");
    }

    private static async Task ExpectTagAsync(SamplePage sample, string id, string duration, bool oneDay = false)
    {
        var width = await sample.NumberAsync("day-width").ConfigureAwait(true);
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        var x = (float)(shape[0] + (shape[2] / 2));
        var y = (float)(shape[1] + (shape[3] / 2));
        await sample.Mouse.MoveAsync(x, y).ConfigureAwait(true);
        await sample.Mouse.DownAsync().ConfigureAwait(true);
        await sample.Mouse.MoveAsync(x + (float)width, y, new() { Steps = 10 }).ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(new Regex(oneDay ? $"^(\\S+) – \\1  {Regex.Escape(duration)}$" : $"^\\S+ – \\S+  {Regex.Escape(duration)}$")).ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Escape").ConfigureAwait(true);
        await sample.Mouse.UpAsync().ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static async Task<string?[]> TimesAsync(SamplePage sample, string id) =>
        [await sample.Cell(id, "Start").GetAttributeAsync("data-time").ConfigureAwait(true), await sample.Cell(id, "Finish").GetAttributeAsync("data-time").ConfigureAwait(true)];

    private static async Task MoveAsync(SamplePage sample, string id, double dx)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        var x = shape[0] + (shape[2] / 2);
        var y = shape[1] + (shape[3] / 2);
        await sample.DragAsync(x, y, x + dx, y).ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private static async Task TypeAsync(SamplePage sample, string id, string text)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        await sample.Cell(id, "Start").ClickAsync().ConfigureAwait(true);
        await sample.Keyboard.InsertTextAsync(text).ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Enter").ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string mode, string path = "hours") =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
