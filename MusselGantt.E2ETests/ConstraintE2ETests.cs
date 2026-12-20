namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class ConstraintE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly Regex TentativeClass = new("mussel-gantt-tentative");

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
    public async Task TheConstraintColumnsTakeATypeFromTheListAndADayFromTheCalendar(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowConstraintColumnsAsync(sample);

        await Expect(sample.Cell("api", "Constraint")).ToHaveTextAsync("指定日以後に開始");
        await Expect(sample.Cell("api", "ConstraintDate")).ToHaveAttributeAsync("data-day", (await sample.DayAsync("api", "start")).ToString(CultureInfo.InvariantCulture));
        await Expect(sample.Cell("review", "Constraint")).ToHaveTextAsync("指定日に開始");
        await Expect(sample.Cell("launch", "Constraint")).ToHaveTextAsync("指定日までに終了");
        await Expect(sample.Cell("build", "Constraint")).ToHaveTextAsync(string.Empty);

        var finish = await sample.DayAsync("pages", "finish");
        var version = await sample.VersionAsync();
        await sample.Cell("pages", "Constraint").ClickAsync();
        await sample.Keyboard.InsertTextAsync("指定日までに終");
        await Expect(sample.PopupItems).ToHaveTextAsync(["指定日までに終了"]);
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("pages", "Constraint")).ToHaveTextAsync("指定日までに終了");
        await Expect(sample.Cell("pages", "ConstraintDate")).ToHaveAttributeAsync("data-day", finish.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(finish, await sample.DayAsync("pages", "finish"));

        await sample.Cell("pages", "ConstraintDate").ClickAsync();
        await sample.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(sample.Page.Locator(".mussel-gantt-popup-calendar .mussel-gantt-popup-focus")).ToHaveAttributeAsync("data-day", finish.ToString(CultureInfo.InvariantCulture));
        await sample.Keyboard.PressAsync("ArrowRight");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("pages", "ConstraintDate")).ToHaveAttributeAsync("data-day", (finish + 1).ToString(CultureInfo.InvariantCulture));
        await sample.RevealAsync("pages");
        await Expect(sample.Bar("pages").Locator("path.mussel-gantt-constraint")).ToHaveCountAsync(1);

        await sample.Cell("pages", "Constraint").ClickAsync();
        await sample.Keyboard.PressAsync("Delete");

        await Expect(sample.Cell("pages", "Constraint")).ToHaveTextAsync(string.Empty);
        await Expect(sample.Cell("pages", "ConstraintDate")).ToHaveTextAsync(string.Empty);
        await Expect(sample.Bar("pages").Locator("path.mussel-gantt-constraint")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ConstrainedTasksStopAtTheirDaysAndFixedOnesRefuseTheDrag(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await ShowConstraintColumnsAsync(sample);
        var width = await sample.NumberAsync("day-width");

        await sample.RevealAsync("api");
        var api = await sample.DayAsync("api", "start");
        await DragByAsync(sample, "api", 3 * width);
        Assert.True(await sample.DayAsync("api", "start") > api);
        await DragByAsync(sample, "api", -10 * width);
        Assert.Equal(api, await sample.DayAsync("api", "start"));
        var mark = await SamplePage.RectAsync(sample.Bar("api").Locator("path.mussel-gantt-constraint"));
        Assert.Equal((await sample.ShapeAsync("api"))[0], mark[0], 1);

        await sample.RevealAsync("review");
        var review = await sample.DayAsync("review", "start");
        var shape = await sample.ShapeAsync("review");
        await sample.DragAsync(X(shape), Y(shape), X(shape) + (2 * width), Y(shape));
        await Expect(sample.Reason).ToHaveTextAsync("このタスクの日付は、制約で決まっています");
        Assert.Equal(review, await sample.DayAsync("review", "start"));

        await sample.RevealAsync("prepare");
        var prepare = await sample.DayAsync("prepare", "start");
        var limit = Int32.Parse(await sample.Cell("launch", "ConstraintDate").GetAttributeAsync("data-day") ?? "0", CultureInfo.InvariantCulture);
        Assert.True(await sample.DayAsync("launch", "start") < limit);
        await DragByAsync(sample, "prepare", 14 * width);

        Assert.True(await sample.DayAsync("prepare", "start") > prepare);
        Assert.Equal(limit, await sample.DayAsync("launch", "start"));
        await Expect(sample.Page.Locator(".mussel-gantt-link.mussel-gantt-link-bad[data-from='prepare'][data-to='launch']")).ToHaveCountAsync(1);
        await Expect(sample.Bar("launch").Locator("path.mussel-gantt-constraint")).Not.ToHaveClassAsync(new Regex("mussel-gantt-constraint-bad"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AsSoonAsPossibleTasksFollowBackPackAndRefuseAStartDrag(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var width = await sample.NumberAsync("day-width");
        var join = await sample.DayAsync("join", "start");

        var version = await sample.VersionAsync();
        await sample.Cell("pages", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("5");
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);

        await Expect(sample.Cell("pages", "Duration")).ToHaveTextAsync("5日");
        var moved = await sample.DayAsync("join", "start");
        Assert.True(moved < join);
        Assert.True(moved > Math.Max(await sample.DayAsync("pages", "finish"), await sample.DayAsync("api", "finish")));

        await sample.RevealAsync("join");
        var shape = await sample.ShapeAsync("join");
        await sample.DragAsync(X(shape), Y(shape), X(shape) + (2 * width), Y(shape));
        await Expect(sample.Reason).ToHaveTextAsync("タスクモードが「できるだけ早く」のため、開始日を変更できません");
        Assert.Equal(moved, await sample.DayAsync("join", "start"));

        await sample.RevealAsync("fix");
        var fix = await sample.DayAsync("fix", "start");
        await DragByAsync(sample, "fix", 3 * width);
        Assert.True(await sample.DayAsync("fix", "start") > fix);

        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「タスクモード」を表示").ClickAsync();
        await Expect(sample.ColumnHeader("Mode")).ToHaveCountAsync(1);
        await sample.ShowColumnsAsync(true);
        version = await sample.VersionAsync();
        await sample.Cell("fix", "Mode").ClickAsync();
        await sample.Keyboard.InsertTextAsync("できる");
        await Expect(sample.PopupItems).ToHaveTextAsync(["できるだけ早く"]);
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);

        Assert.Equal(fix, await sample.DayAsync("fix", "start"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ThePreviewDrawsTheMoveInPlaceAndWaitsForEnterOrEscape(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await TurnOnPreviewAsync(sample);
        var width = await sample.NumberAsync("day-width");
        await sample.RevealAsync("prepare");
        var prepare = await sample.DayAsync("prepare", "start");
        var launch = await sample.DayAsync("launch", "start");
        var version = await sample.VersionAsync();

        var shape = await sample.ShapeAsync("prepare");
        await sample.DragAsync(X(shape), Y(shape), X(shape) + (3 * width), Y(shape));

        await Expect(Preview(sample)).ToBeVisibleAsync();
        await Expect(Preview(sample).Locator(".mussel-gantt-preview-text")).ToHaveTextAsync("2 件のタスクの日程が変更されます");
        await Expect(sample.Bar("prepare")).ToHaveClassAsync(TentativeClass);
        await Expect(sample.Bar("launch")).ToHaveClassAsync(TentativeClass);
        await Expect(sample.Page.Locator(".mussel-gantt-origins .mussel-gantt-task.mussel-gantt-origin")).ToHaveCountAsync(3);
        await Expect(sample.Page.Locator(".mussel-gantt-preview-confirm")).ToBeFocusedAsync();
        Assert.True(await sample.DayAsync("launch", "start") > launch);
        Assert.Equal(version, await sample.VersionAsync());

        await sample.Keyboard.PressAsync("Tab");
        await Expect(sample.Page.Locator(".mussel-gantt-preview-cancel")).ToBeFocusedAsync();
        await sample.Keyboard.PressAsync("Shift+Tab");
        await Expect(sample.Page.Locator(".mussel-gantt-preview-confirm")).ToBeFocusedAsync();
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(sample.Page.Locator(".mussel-gantt-menu")).ToHaveCountAsync(0);

        await sample.Keyboard.PressAsync("Escape");

        await Expect(Preview(sample)).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-tentative")).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-origins")).ToHaveCountAsync(0);
        Assert.Equal(prepare, await sample.DayAsync("prepare", "start"));
        Assert.Equal(launch, await sample.DayAsync("launch", "start"));
        Assert.Equal(version, await sample.VersionAsync());

        shape = await sample.ShapeAsync("prepare");
        await sample.DragAsync(X(shape), Y(shape), X(shape) + (3 * width), Y(shape));
        await Expect(Preview(sample)).ToBeVisibleAsync();
        await sample.Keyboard.PressAsync("Enter");
        await sample.WaitForSettledAsync(version);

        await Expect(Preview(sample)).ToHaveCountAsync(0);
        Assert.True(await sample.DayAsync("prepare", "start") > prepare);
        Assert.True(await sample.DayAsync("launch", "start") > launch);
        await Expect(sample.Page.Locator(".mussel-gantt-bars .mussel-gantt-tentative")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CellInputIsPreviewedAndOtherEditsWaitForTheAnswer(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await TurnOnPreviewAsync(sample);
        await sample.RevealAsync("prepare");
        var version = await sample.VersionAsync();
        var duration = await sample.Cell("prepare", "Duration").TextContentAsync();

        await sample.Cell("prepare", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("5");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(Preview(sample)).ToBeVisibleAsync();
        await Expect(sample.Cell("prepare", "Duration")).ToHaveTextAsync("5日");
        await Expect(sample.Cell("prepare", "Duration")).ToHaveClassAsync(TentativeClass);
        await Expect(sample.Cell("launch", "Start")).ToHaveClassAsync(TentativeClass);
        await Expect(sample.Cell("prepare", "Start")).Not.ToHaveClassAsync(TentativeClass);

        await sample.Keyboard.TypeAsync("x");
        await sample.Keyboard.PressAsync("Delete");
        var shape = await sample.ShapeAsync("fix");
        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + 60, Y(shape), new() { Steps = 5 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        await sample.Mouse.UpAsync();
        await Expect(Preview(sample)).ToBeVisibleAsync();

        await sample.Page.Locator(".mussel-gantt-preview-cancel").ClickAsync();

        await Expect(Preview(sample)).ToHaveCountAsync(0);
        await Expect(sample.Cell("prepare", "Duration")).ToHaveTextAsync(duration ?? string.Empty);
        await Expect(sample.Page.Locator(".mussel-gantt-cell.mussel-gantt-tentative")).ToHaveCountAsync(0);
        await Expect(sample.Cell("fix", "Name")).ToHaveTextAsync("不具合修正");
        Assert.Equal(version, await sample.VersionAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ARefusalAfterTheConfirmBringsTheBarsBack(string mode)
    {
        var sample = await OpenAsync("?refuse=true", mode);
        await TurnOnPreviewAsync(sample);
        var width = await sample.NumberAsync("day-width");
        await sample.RevealAsync("prepare");
        var prepare = await sample.DayAsync("prepare", "start");
        var launch = await sample.DayAsync("launch", "start");

        var shape = await sample.ShapeAsync("prepare");
        await sample.DragAsync(X(shape), Y(shape), X(shape) + (3 * width), Y(shape));
        await Expect(Preview(sample)).ToBeVisibleAsync();
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(Preview(sample)).ToHaveCountAsync(0);
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        Assert.Equal(prepare, await sample.DayAsync("prepare", "start"));
        Assert.Equal(launch, await sample.DayAsync("launch", "start"));
    }

    [Fact]
    public async Task TheAnswerLimitDoesNotRunWhileThePreviewWaits()
    {
        var sample = opened = await app.OpenBlankAsync();
        await sample.Page.Clock.InstallAsync();
        await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/wasm?redirect={Uri.EscapeDataString("/?commit=wait")}");
        await sample.WaitForGanttAsync();
        await TurnOnPreviewAsync(sample);
        await sample.RevealAsync("prepare");

        await sample.Cell("prepare", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("5");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(Preview(sample)).ToBeVisibleAsync();
        await sample.Page.Clock.FastForwardAsync(61_000);
        await sample.Page.WaitForTimeoutAsync(200);
        await Expect(Preview(sample)).ToBeVisibleAsync();
        await Expect(sample.ActiveCell("prepare", "Duration")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Enter");

        await Expect(Preview(sample)).ToHaveCountAsync(0);
        await Expect(sample.Cell("prepare", "Duration")).ToHaveTextAsync("5日");
        await Expect(sample.ActiveCell("launch", "Duration")).ToHaveCountAsync(1);
    }

    private static ILocator Preview(SamplePage sample) => sample.Page.Locator(".mussel-gantt-preview");

    private static async Task ShowConstraintColumnsAsync(SamplePage sample)
    {
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right }).ConfigureAwait(true);
        await sample.MenuItem("「制約タイプ」を表示").ClickAsync().ConfigureAwait(true);
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right }).ConfigureAwait(true);
        await sample.MenuItem("「制約の指定日」を表示").ClickAsync().ConfigureAwait(true);
        await Expect(sample.ColumnHeader("ConstraintDate")).ToHaveCountAsync(1).ConfigureAwait(true);
        await sample.ShowColumnsAsync(true).ConfigureAwait(true);
    }

    private static async Task TurnOnPreviewAsync(SamplePage sample)
    {
        var item = sample.Page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = "変更プレビュー", Exact = true });
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right }).ConfigureAwait(true);
        await Expect(item).ToHaveAttributeAsync("aria-checked", "false").ConfigureAwait(true);
        await item.ClickAsync().ConfigureAwait(true);
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right }).ConfigureAwait(true);
        await Expect(item).ToHaveAttributeAsync("aria-checked", "true").ConfigureAwait(true);
        await sample.Keyboard.PressAsync("Escape").ConfigureAwait(true);
        await Expect(sample.Page.Locator(".mussel-gantt-menu")).ToHaveCountAsync(0).ConfigureAwait(true);
    }

    private static async Task DragByAsync(SamplePage sample, string id, double distance)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        var shape = await sample.ShapeAsync(id).ConfigureAwait(true);
        await sample.DragAsync(X(shape), Y(shape), X(shape) + distance, Y(shape)).ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
