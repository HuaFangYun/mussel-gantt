namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class FilterE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheSearchBoxFiltersOnEnterOrWhenItLosesTheFocusAndTheCrossOrF3ShowsEveryRow(string mode)
    {
        var sample = await OpenAsync(mode);
        var search = Search(sample);
        var all = await sample.DataAsync("rows");

        await search.FillAsync("確認 2.1");
        await sample.Page.WaitForTimeoutAsync(300);
        Assert.Equal(all, await sample.DataAsync("rows"));

        await search.PressAsync("Enter");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "6");
        Assert.Equal(["p1", "p1g0", "p1g0t18", "p1g9", "p1g9t18"], await IdsAsync(sample));
        await Expect(sample.Cell("p1g9t18", "Number")).ToHaveTextAsync("402");

        await search.FillAsync("確認 3.5");
        await search.PressAsync("Tab");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "4");
        Assert.Equal(["p2", "p2g4", "p2g4t18"], await IdsAsync(sample));

        await sample.Page.Locator(".page-tools .mud-input-clear-button").ClickAsync();

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", all!);
        await Expect(search).ToHaveValueAsync(string.Empty);

        await search.FillAsync("確認 2.1");
        await search.PressAsync("Enter");
        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "6");
        await sample.Cell("p1", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("F3");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", all!);
        await Expect(search).ToHaveValueAsync(string.Empty);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AFilteredScheduleScrollsToItsLastRowsAndAnEditedTaskStaysUntilTheFilterIsAppliedAgain(string mode)
    {
        var sample = await OpenAsync(mode);
        var search = Search(sample);
        var height = await sample.Scroller.EvaluateAsync<double>("e => e.scrollHeight");

        await search.FillAsync("確認");
        await search.PressAsync("Enter");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "106");
        Assert.True(await sample.Scroller.EvaluateAsync<double>("e => e.scrollHeight") < height);
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0], 1_000_000);
        await sample.WaitForWindowAsync();
        await Expect(sample.Row("p4g9t18")).ToBeInViewportAsync();
        await Expect(sample.Cell("p4g9t18", "Number")).ToHaveTextAsync("1005");
        Assert.Equal(["p4g8t18", "p4g9", "p4g9t18"], (await IdsAsync(sample))[^3..]);

        await sample.Cell("p4g9t18", "Name").ClickAsync();
        await sample.Keyboard.TypeAsync("done");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("p4g9t18", "Name")).ToHaveTextAsync("done");
        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "106");

        await sample.Keyboard.PressAsync("Control+F3");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "104");
        await Expect(sample.Row("p4g9t18")).ToHaveCountAsync(0);
        await Expect(sample.Row("p4g9")).ToHaveCountAsync(0);
        Assert.Equal(0, (await sample.ScrollAsync())[1]);

        await sample.ScrollToAsync(scroll[0], 1_000_000);
        await sample.WaitForWindowAsync();
        await sample.Cell("p4g8t18", "Number").ClickAsync();
        await Expect(sample.Row("p4g8t18")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
        await Expect(sample.Root).Not.ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await sample.Keyboard.PressAsync("F3");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "1006");
        await Expect(sample.Root).ToHaveClassAsync(new Regex("mussel-gantt-movable"));
        await sample.WaitForWindowAsync();
        await Expect(sample.Row("p4g8t18")).ToBeInViewportAsync();
        await Expect(sample.Row("p4g8t18")).ToHaveClassAsync(new Regex("mussel-gantt-selected"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheActiveRowKeepsItsHeightWhenTheFilterChangesAndWithoutItTheViewGoesToTheTop(string mode)
    {
        var sample = await OpenAsync(mode);
        var search = Search(sample);
        var all = await sample.DataAsync("rows");
        var scroll = await sample.ScrollAsync();
        await sample.ScrollToAsync(scroll[0], (401 * await sample.NumberAsync("row-height")) - 200);
        await sample.WaitForWindowAsync();
        await sample.Cell("p1g9t18", "Number").ClickAsync();
        var top = await TopAsync(sample, "p1g9t18");

        await search.FillAsync("確認");
        await search.PressAsync("Enter");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "106");
        Assert.Equal(top, await TopAsync(sample, "p1g9t18"), 1.0);

        await sample.Page.Locator(".page-tools .mud-input-clear-button").ClickAsync();

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", all!);
        Assert.Equal(top, await TopAsync(sample, "p1g9t18"), 1.0);

        await sample.Cell("p1g9t17", "Number").ClickAsync();
        await search.FillAsync("確認");
        await search.PressAsync("Enter");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", "106");
        Assert.Equal(0, (await sample.ScrollAsync())[1]);

        await sample.Cell("p0g2t18", "Number").ClickAsync();
        await sample.ScrollToAsync(scroll[0], 7);
        await sample.Page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        top = await TopAsync(sample, "p0g2t18");
        await sample.Keyboard.PressAsync("F3");

        await Expect(sample.Root).ToHaveAttributeAsync("data-rows", all!);
        Assert.Equal(top, await TopAsync(sample, "p0g2t18"), 1.0);
        Assert.True((await sample.ScrollAsync())[1] > 0);
    }

    private static async Task<double> TopAsync(SamplePage sample, string id)
    {
        await sample.WaitForWindowAsync().ConfigureAwait(true);
        return (await SamplePage.RectAsync(sample.Row(id)).ConfigureAwait(true))[1];
    }

    private static ILocator Search(SamplePage sample) => sample.Page.Locator("input[data-action=search]");

    private static Task<string[]> IdsAsync(SamplePage sample) => sample.Rows.EvaluateAllAsync<string[]>("rows => rows.map(r => r.dataset.id)");

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync("large", ForcedMode ?? mode).ConfigureAwait(true);
}
