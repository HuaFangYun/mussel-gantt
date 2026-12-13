namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class TouchE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task AFingerPansTheTimeline(string mode)
    {
        var sample = await OpenAsync(mode);
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var x = table[0] + table[2] + 400;
        var y = body[1] + 520;
        var before = await sample.ScrollAsync();

        await sample.SwipeAsync(x, y, x - 200, y);

        var after = await sample.ScrollAsync();
        Assert.Equal(before[0] + 200, after[0], 2);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ALongPressDragsABar(string mode)
    {
        var sample = await OpenAsync(mode);
        var start = await sample.DayAsync("data", "start");
        var width = await sample.NumberAsync("day-width");
        var shape = await sample.ShapeAsync("data");
        var version = await sample.VersionAsync();
        var x = shape[0] + (shape[2] / 2);
        var y = shape[1] + (shape[3] / 2);

        await sample.SwipeAsync(x, y, x + (7 * width), y, hold: 600);
        await sample.WaitForSettledAsync(version);

        Assert.Equal(NextWorkingDay(start + 7), await sample.DayAsync("data", "start"));
    }

    [Fact]
    public async Task ALongPressedBarNearTheRightEdgeScrollsTheTimelineOnlyOnceTheFingerMovesTowardTheEdge()
    {
        var sample = await OpenAsync("server");
        var shape = await sample.NearAnEdgeAsync("fix", true);
        var (x, y) = (shape[0] + (shape[2] / 2), shape[1] + (shape[3] / 2));
        var before = (await sample.ScrollAsync())[0];

        await sample.TouchAsync("touchStart", (x, y));
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-armed"));
        await sample.TouchAsync("touchMove", (x - 12, y));
        await sample.TouchAsync("touchMove", (x + 6, y));
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(before, (await sample.ScrollAsync())[0]);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);

        await sample.TouchAsync("touchMove", (x + 9, y));
        await sample.Page.WaitForFunctionAsync("(left) => document.querySelector('.mussel-gantt-scroller').scrollLeft > left", before);
        await sample.TouchAsync("touchCancel");
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATapSelectsAndAQuickSwipeDoesNotDrag(string mode)
    {
        var sample = await OpenAsync(mode);
        var start = await sample.DayAsync("data", "start");
        var shape = await sample.ShapeAsync("data");
        var x = shape[0] + (shape[2] / 2);
        var y = shape[1] + (shape[3] / 2);

        await sample.TouchAsync("touchStart", (x, y));
        await sample.TouchAsync("touchEnd");
        await Expect(sample.Bar("data")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("mussel-gantt-selected"));
        await sample.SwipeAsync(x, y, x + 150, y);
        await sample.Page.WaitForTimeoutAsync(300);

        Assert.Equal(start, await sample.DayAsync("data", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task PinchingZoomsTheTimeline(string mode)
    {
        var sample = await OpenAsync(mode);
        var body = await SamplePage.RectAsync(sample.Body);
        var table = await SamplePage.RectAsync(sample.Table);
        var x = table[0] + table[2] + 300;
        var y = body[1] + 450;
        var before = await sample.NumberAsync("day-width");

        await sample.TouchAsync("touchStart", (x - 40, y), (x + 40, y));
        for (var i = 1; i <= 10; i++)
        {
            await sample.TouchAsync("touchMove", (x - 40 - (i * 4), y), (x + 40 + (i * 4), y));
            await sample.Page.WaitForTimeoutAsync(16);
        }

        await sample.TouchAsync("touchEnd");
        await sample.Page.WaitForFunctionAsync("width => Number(document.querySelector('.mussel-gantt').dataset.dayWidth) > width", before);

        Assert.InRange(await sample.NumberAsync("day-width"), before * 1.8, before * 2.2);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ASwipeOverTheTableShiftsItsColumns(string mode)
    {
        var sample = await OpenAsync(mode);
        var table = await SamplePage.RectAsync(sample.Table);
        var y = table[1] + 300;
        var x = table[0] + table[2] - 60;

        await sample.SwipeAsync(x, y, x - 150, y);

        var shift = await sample.Table.EvaluateAsync<string>("e => e.style.getPropertyValue('--mussel-gantt-shift')");
        Assert.Equal("-150px", shift);
    }

    private static int NextWorkingDay(int day) =>
        DateOnly.FromDayNumber(day).DayOfWeek switch
        {
            DayOfWeek.Saturday => day + 2,
            DayOfWeek.Sunday => day + 1,
            _ => day
        };

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, touch: true).ConfigureAwait(true);
}
