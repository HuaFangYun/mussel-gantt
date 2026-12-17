namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class BindingE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly DateTime Monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7) - 7);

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
    public async Task TheAppObjectsFollowTheViewAndSavingGivesTheNewTaskItsId(string mode)
    {
        var sample = await OpenAsync(mode);

        await sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new .mussel-gantt-cell[data-col='Name']").ClickAsync();
        await sample.Keyboard.InsertTextAsync("新しい作業");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(Item(sample, "新しい作業")).ToHaveCountAsync(1);
        await Expect(Item(sample, "新しい作業").Locator("td").First).ToHaveTextAsync("-1");
        await sample.Cell("2", "Name").ClickAsync();
        await sample.Keyboard.InsertTextAsync("要件");
        await sample.Keyboard.PressAsync("Enter");
        await sample.Page.Locator("[data-action=save]").ClickAsync();

        await Expect(Item(sample, "新しい作業").Locator("td").First).ToHaveTextAsync("8");
        await Expect(sample.Row("8")).ToHaveCountAsync(1);
        await Expect(Item(sample, "要件").Locator("td").First).ToHaveTextAsync("2");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ChangingAnAppObjectPushesTheSuccessorsAndWritesThemBack(string mode)
    {
        var sample = await OpenAsync(mode);

        await sample.Page.Locator("[data-action=change]").ClickAsync();

        await Expect(Item(sample, "画面の設計").Locator("td").Nth(3)).ToHaveTextAsync(Day(17));
        await Expect(Item(sample, "画面の作成").Locator("td").Nth(2)).ToHaveTextAsync(Day(18));
        await Expect(Item(sample, "準備").Locator("td").Nth(3)).ToHaveTextAsync(Day(17));
        await Expect(sample.Cell("5", "Start")).ToContainTextAsync(Day(18));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheCorrectorMovesTheStartToTheNextMondayKeepingTheDuration(string mode)
    {
        var sample = await OpenAsync(mode);

        await sample.Page.Locator("input[data-action=monday]").CheckAsync();
        await sample.Cell("7", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("Alt+ArrowRight");

        await Expect(Item(sample, "確かめ").Locator("td").Nth(2)).ToHaveTextAsync(Day(28));
        await Expect(Item(sample, "確かめ").Locator("td").Nth(3)).ToHaveTextAsync(Day(30));
        await sample.Page.Locator("input[data-action=monday]").UncheckAsync();
        await sample.Cell("7", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("Alt+ArrowRight");
        await Expect(Item(sample, "確かめ").Locator("td").Nth(2)).ToHaveTextAsync(Day(29));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheSplitterAndTheColumnBordersFollowTheWidthsTheAppSnapsTo(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.Page.Locator("input[data-action=snap]").CheckAsync();
        var table = await SamplePage.RectAsync(sample.Table);
        var splitter = await SamplePage.RectAsync(sample.Splitter);
        var x = splitter[0] + (splitter[2] / 2);
        var y = splitter[1] + (splitter[3] / 2);

        await sample.DragAsync(x, y, x + 75, y);
        await Expect(sample.Table).ToHaveCSSAsync("width", $"{Snap(table[2] + 75)}px");

        splitter = await SamplePage.RectAsync(sample.Splitter);
        x = splitter[0] + (splitter[2] / 2);
        await sample.DragAsync(x, y, x + 5, y);
        await Expect(sample.Table).ToHaveCSSAsync("width", $"{Snap(table[2] + 75)}px");

        var header = await SamplePage.RectAsync(sample.ColumnHeader("Name"));
        x = header[0] + header[2] - 1;
        y = header[1] + (header[3] / 2);
        await sample.DragAsync(x, y, x + 35, y);
        await Expect(sample.Cell("2", "Name")).ToHaveCSSAsync("width", $"{Snap(header[2] + 35)}px");
    }

    private static string Day(int offset) => Monday.AddDays(offset).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

    private static double Snap(double width) => Math.Round(width / 20) * 20;

    private static ILocator Item(SamplePage sample, string name) =>
        sample.Page.Locator("[data-values=items] tbody tr").Filter(new() { Has = sample.Page.Locator("td:nth-child(2)", new() { HasTextRegex = new($"^{name}$") }) });

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync("binding", ForcedMode ?? mode).ConfigureAwait(true);
}
