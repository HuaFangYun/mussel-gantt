namespace MusselGantt.E2ETests;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class ResourceE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_MODE");

    private static readonly Regex Overallocated = new("mussel-gantt-overallocated");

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
    public async Task TheResourcePageOpensWithTheTeamsThePeopleAndTheUnassignedRowAndSwitchesToTheTaskView(string mode)
    {
        var sample = await OpenAsync(mode);
        var people = sample.Page.Locator(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource");

        Assert.Equal(["dev", "aoki", "sato", "suzuki", "ui", "tanaka", "ito", string.Empty], await people.EvaluateAllAsync<string[]>("rows => rows.map(x => x.dataset.resource)"));
        foreach (var resource in new[] { "dev", "aoki", "ui", "ito" })
        {
            await Expect(Person(sample, resource)).ToHaveClassAsync(Overallocated);
        }

        await Expect(Person(sample, "sato")).Not.ToHaveClassAsync(Overallocated);
        await Expect(Person(sample, string.Empty)).ToHaveTextAsync(new Regex("割り当てられていないタスク"));
        await Expect(TaskRow(sample, "manual", string.Empty)).ToHaveCountAsync(1);
        await Expect(TaskRow(sample, "launch", string.Empty)).ToHaveCountAsync(1);
        await Expect(sample.Row("icons")).ToHaveCountAsync(2);

        await sample.Page.Locator("[data-action=view-mode]").GetByText("タスク", new() { Exact = true }).ClickAsync();
        await Expect(people).ToHaveCountAsync(0);
        await Expect(sample.Row("icons")).ToHaveCountAsync(1);
        await Expect(sample.Row("design")).ToHaveCountAsync(1);

        await sample.Page.Locator("[data-action=view-mode]").GetByText("リソース", new() { Exact = true }).ClickAsync();
        await Expect(people).ToHaveCountAsync(8);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task LoadCellsShowTheRateOfEachDayTheTeamTotalsAndThePersonalCalendar(string mode)
    {
        var sample = await OpenAsync(mode);
        var monday = await StartAsync(sample, "api", "aoki");

        Assert.Equal(["青木\n8時間 / 8時間 (100%)", "mussel-gantt-load"], await LoadAsync(sample, "青木", monday));
        Assert.Equal(["青木\n16時間 / 8時間 (200%)", "mussel-gantt-load mussel-gantt-load-over"], await LoadAsync(sample, "青木", monday + 3));
        Assert.Equal(["開発チーム\n24時間 / 24時間 (100%)", "mussel-gantt-load mussel-gantt-load-over"], await LoadAsync(sample, "開発チーム", monday + 3));
        Assert.Equal(["デザインチーム\n12時間 / 16時間 (75%)", "mussel-gantt-load mussel-gantt-load-over"], await LoadAsync(sample, "デザインチーム", monday + 4));

        Assert.Equal(["佐藤\n8時間 / 8時間 (100%)", "mussel-gantt-load"], await LoadAsync(sample, "佐藤", monday + 7));
        Assert.Empty(await LoadAsync(sample, "佐藤", monday + 8));
        Assert.Empty(await LoadAsync(sample, "佐藤", monday + 9));
        Assert.Equal(["佐藤\n8時間 / 8時間 (100%)", "mussel-gantt-load"], await LoadAsync(sample, "佐藤", monday + 10));
        Assert.Equal(monday + 14, Int32.Parse(await (await BarAsync(sample, "pages", "sato")).GetAttributeAsync("data-finish") ?? "0", CultureInfo.InvariantCulture));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarToAnotherPersonReassignsItOnTheirCalendarAndUndoRestoresIt(string mode)
    {
        var sample = await OpenAsync(mode);
        var bar = await BarAsync(sample, "batch", "aoki");
        var start = await bar.GetAttributeAsync("data-start");
        var finish = Int32.Parse(await bar.GetAttributeAsync("data-finish") ?? "0", CultureInfo.InvariantCulture);
        var version = await sample.VersionAsync();
        var shape = await SamplePage.RectAsync(bar.Locator(".mussel-gantt-rest").First);
        var target = await SamplePage.RectAsync(Person(sample, "sato"));

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape), (float)(target[1] + (target[3] / 2)), new() { Steps = 10 });
        var ghost = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest").First);
        Assert.InRange(ghost[1] + (ghost[3] / 2), target[1], target[1] + target[3]);
        await Expect(sample.Page.Locator(".mussel-gantt-tag")).ToHaveTextAsync(new Regex("\\s4日$"));
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(TaskRow(sample, "batch", "aoki")).ToHaveCountAsync(0);
        await Expect(TaskRow(sample, "batch", "sato").Locator(".mussel-gantt-cell[data-col='Resources']")).ToHaveTextAsync("佐藤");
        var moved = await BarAsync(sample, "batch", "sato");
        Assert.Equal(start, await moved.GetAttributeAsync("data-start"));
        Assert.Equal((finish + 2).ToString(CultureInfo.InvariantCulture), await moved.GetAttributeAsync("data-finish"));
        var placed = await SamplePage.RectAsync(moved.Locator(".mussel-gantt-rest").First);
        Assert.Equal(placed[0], ghost[0], 0.5);
        Assert.Equal(placed[2], ghost[2], 0.5);
        await Expect(Person(sample, "aoki")).Not.ToHaveClassAsync(Overallocated);
        await Expect(Person(sample, "sato")).ToHaveClassAsync(Overallocated);

        await sample.Keyboard.PressAsync("Control+z");
        await Expect(TaskRow(sample, "batch", "aoki")).ToHaveCountAsync(1);
        await Expect(TaskRow(sample, "batch", "sato")).ToHaveCountAsync(0);
        Assert.Equal(finish.ToString(CultureInfo.InvariantCulture), await (await BarAsync(sample, "batch", "aoki")).GetAttributeAsync("data-finish"));
        await Expect(Person(sample, "aoki")).ToHaveClassAsync(Overallocated);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarOverAnotherRowOfItsAssigneeKeepsTheGhostInTheGrabbedRowAndChangesNothing(string mode)
    {
        var sample = await OpenAsync(mode);
        var bar = await BarAsync(sample, "batch", "aoki");
        var start = await bar.GetAttributeAsync("data-start");
        var finish = await bar.GetAttributeAsync("data-finish");
        var version = await sample.VersionAsync();
        var shape = await SamplePage.RectAsync(bar.Locator(".mussel-gantt-rest").First);
        var grabbed = await SamplePage.RectAsync(TaskRow(sample, "batch", "aoki"));
        var other = await SamplePage.RectAsync(Person(sample, "sato"));
        var same = await SamplePage.RectAsync(TaskRow(sample, "api", "aoki"));
        var ghost = sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest").First;

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape), (float)(other[1] + (other[3] / 2)), new() { Steps = 10 });
        var moved = await SamplePage.RectAsync(ghost);
        Assert.InRange(moved[1] + (moved[3] / 2), other[1], other[1] + other[3]);
        await sample.Mouse.MoveAsync(X(shape), (float)(same[1] + (same[3] / 2)), new() { Steps = 10 });
        var kept = await SamplePage.RectAsync(ghost);
        Assert.InRange(kept[1] + (kept[3] / 2), grabbed[1], grabbed[1] + grabbed[3]);
        await sample.Mouse.UpAsync();

        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);
        Assert.Equal(version, await sample.VersionAsync());
        await Expect(TaskRow(sample, "batch", "aoki")).ToHaveCountAsync(1);
        var after = await BarAsync(sample, "batch", "aoki");
        Assert.Equal(start, await after.GetAttributeAsync("data-start"));
        Assert.Equal(finish, await after.GetAttributeAsync("data-finish"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarOntoAHolidayOfItsAssigneeStartsAfterTheHoliday(string mode)
    {
        var sample = await OpenAsync(mode);
        var monday = await StartAsync(sample, "api", "aoki");
        var width = await sample.NumberAsync("day-width");
        var bar = await BarAsync(sample, "pages", "sato");
        var version = await sample.VersionAsync();
        var shape = await SamplePage.RectAsync(bar.Locator(".mussel-gantt-rest").First);

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(4 * width), Y(shape), new() { Steps = 10 });
        var ghost = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest").First);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        Assert.Equal(monday + 10, await StartAsync(sample, "pages", "sato"));
        Assert.Equal(ghost[0], (await SamplePage.RectAsync((await BarAsync(sample, "pages", "sato")).Locator(".mussel-gantt-rest").First))[0], 0.5);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheUnassignedRowTakesAndGivesTasksAndTheOtherAssigneeKeepsTheUnits(string mode)
    {
        var sample = await OpenAsync(mode);

        await ReassignAsync(sample, "icons", "suzuki", "tanaka");
        await Expect(TaskRow(sample, "icons", "suzuki")).ToHaveCountAsync(0);
        await Expect(TaskRow(sample, "icons", "ito")).ToHaveCountAsync(1);
        await Expect(TaskRow(sample, "icons", "tanaka").Locator(".mussel-gantt-cell[data-col='Resources']")).ToHaveTextAsync("伊藤[50%],田中[50%]");

        await ReassignAsync(sample, "review", "suzuki", string.Empty);
        await Expect(TaskRow(sample, "review", "suzuki")).ToHaveCountAsync(0);
        await Expect(TaskRow(sample, "review", string.Empty).Locator(".mussel-gantt-cell[data-col='Resources']")).ToHaveTextAsync(string.Empty);

        await ReassignAsync(sample, "manual", string.Empty, "ito");
        await Expect(TaskRow(sample, "manual", string.Empty)).ToHaveCountAsync(0);
        await Expect(TaskRow(sample, "manual", "ito").Locator(".mussel-gantt-cell[data-col='Resources']")).ToHaveTextAsync("伊藤");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CollapsingAPersonStacksTheOverlappingBarsAndACollapsedTeamShowsOnlyTheTotals(string mode)
    {
        var sample = await OpenAsync(mode);
        var monday = await StartAsync(sample, "api", "aoki");
        var rowHeight = await sample.NumberAsync("row-height");

        await Person(sample, "aoki").Locator(".mussel-gantt-toggle").ClickAsync();
        await Expect(Person(sample, "aoki")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(TaskRow(sample, "api", "aoki")).ToHaveCountAsync(0);
        var aoki = await SamplePage.RectAsync(Person(sample, "aoki"));
        Assert.Equal(2 * rowHeight, aoki[3], 0.5);
        Assert.Equal(aoki[1] + aoki[3], (await SamplePage.RectAsync(Person(sample, "sato")))[1], 0.5);
        var index = await IndexAsync(Person(sample, "aoki"));
        var lanes = sample.Page.Locator($".mussel-gantt-bars .mussel-gantt-task[data-row='{index}']");
        await Expect(lanes).ToHaveCountAsync(2);
        await Expect(sample.Page.Locator($".mussel-gantt-bars .mussel-gantt-task[data-id='batch'][data-row='{index}'][data-lane='1']")).ToHaveCountAsync(1);
        Assert.True(await sample.Page.Locator(".mussel-gantt-over-mark").CountAsync() > 0);

        await Person(sample, "dev").Locator(".mussel-gantt-toggle").ClickAsync();
        await Expect(Person(sample, "aoki")).ToHaveCountAsync(0);
        Assert.Equal(rowHeight, (await SamplePage.RectAsync(Person(sample, "dev")))[3], 0.5);
        await Expect(sample.Page.Locator($".mussel-gantt-bars .mussel-gantt-task[data-row='{await IndexAsync(Person(sample, "dev"))}']")).ToHaveCountAsync(0);
        Assert.Equal(["開発チーム\n24時間 / 24時間 (100%)", "mussel-gantt-load mussel-gantt-load-over"], await LoadAsync(sample, "開発チーム", monday + 3));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task DraggingABarAlongItsRowBelowACollapsedPersonKeepsTheGhostInItsRowAndKeepsTheAssignee(string mode)
    {
        var sample = await OpenAsync(mode);
        var monday = await StartAsync(sample, "api", "aoki");
        var width = await sample.NumberAsync("day-width");

        await Person(sample, "aoki").Locator(".mussel-gantt-toggle").ClickAsync();
        await Expect(Person(sample, "aoki")).ToHaveAttributeAsync("aria-expanded", "false");
        var version = await sample.VersionAsync();
        var shape = await SamplePage.RectAsync((await BarAsync(sample, "pages", "sato")).Locator(".mussel-gantt-rest").First);
        var row = await SamplePage.RectAsync(TaskRow(sample, "pages", "sato"));

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape) + (float)(4 * width), Y(shape), new() { Steps = 10 });
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(1);
        var ghost = await SamplePage.RectAsync(sample.Page.Locator(".mussel-gantt-ghost .mussel-gantt-rest").First);
        Assert.InRange(ghost[1] + (ghost[3] / 2), row[1], row[1] + row[3]);
        await sample.Mouse.UpAsync();
        await sample.WaitForSettledAsync(version);

        await Expect(TaskRow(sample, "pages", "suzuki")).ToHaveCountAsync(0);
        await Expect(TaskRow(sample, "pages", "sato")).ToHaveCountAsync(1);
        Assert.Equal(monday + 10, await StartAsync(sample, "pages", "sato"));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AReassignWaitingBehindAnotherAnswerIsRefusedAfterTheViewSwitchedToTheTasks(string mode)
    {
        var sample = await OpenAsync(mode);
        var width = await sample.NumberAsync("day-width");
        var start = await StartAsync(sample, "batch", "aoki");
        var api = await SamplePage.RectAsync((await BarAsync(sample, "api", "aoki")).Locator(".mussel-gantt-rest").First);
        await sample.HoldAnswersAsync("CommitTaskAsync");

        await sample.DragAsync(X(api), Y(api), X(api) + width, Y(api));
        await sample.WaitForHeldAsync(1);
        var batch = await SamplePage.RectAsync((await BarAsync(sample, "batch", "aoki")).Locator(".mussel-gantt-rest").First);
        var sato = await SamplePage.RectAsync(Person(sample, "sato"));
        await sample.Mouse.MoveAsync(X(batch), Y(batch));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(batch) + (float)(2 * width), Y(sato), new() { Steps = 10 });
        await sample.Page.WaitForFunctionAsync(
            "([top, bottom]) => { const b = [...document.querySelectorAll('.mussel-gantt-ghost .mussel-gantt-rest')].at(-1)?.getBoundingClientRect(); return (b !== undefined) && (b.y + (b.height / 2) >= top) && (b.y + (b.height / 2) <= bottom); }",
            new[] { sato[1], sato[1] + sato[3] });
        await sample.Mouse.UpAsync();
        await sample.Page.Locator("[data-action=view-mode]").GetByText("タスク", new() { Exact = true }).ClickAsync();
        await Expect(Person(sample, "aoki")).ToHaveCountAsync(0);
        await sample.ReleaseAnswerAsync();
        var answer = await sample.AnswerAsync("CommitReassignAsync");

        Assert.Equal(start, await sample.DayAsync("batch", "start"));
        Assert.False(answer.GetProperty("accepted").GetBoolean());
        await Expect(sample.Reason).ToHaveTextAsync("スケジュールが変更されました。再実行してください");
        await sample.Page.Locator("[data-action=view-mode]").GetByText("リソース", new() { Exact = true }).ClickAsync();
        await Expect(TaskRow(sample, "batch", "aoki")).ToHaveCountAsync(1);
        await Expect(TaskRow(sample, "batch", "sato")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task TheDropRowsThatArriveAfterTheRowsChangedOfferNoRowAndChangeNothing()
    {
        var sample = await OpenAsync("server");
        var version = await sample.VersionAsync();
        var shape = await SamplePage.RectAsync((await BarAsync(sample, "pages", "sato")).Locator(".mussel-gantt-rest").First);
        await sample.HoldAnswersAsync("DropRows");

        await sample.Mouse.MoveAsync(X(shape), Y(shape));
        await sample.Mouse.DownAsync();
        await sample.Mouse.MoveAsync(X(shape), Y(shape) + 8, new() { Steps = 4 });
        await sample.WaitForHeldAsync(1);
        await sample.Page.EvaluateAsync("() => window.bridge.invokeMethodAsync('ToggleResourceAsync', 'aoki')");
        await Expect(Person(sample, "aoki")).ToHaveAttributeAsync("aria-expanded", "false");
        var sato = await SamplePage.RectAsync(Person(sample, "sato"));
        await sample.Mouse.MoveAsync(X(shape), Y(sato), new() { Steps = 4 });
        await sample.ReleaseAnswerAsync();
        var ghosts = await sample.Page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('.mussel-gantt-ghost .mussel-gantt-rest')].map(x => { const b = x.getBoundingClientRect(); return b.y + (b.height / 2); })");
        await sample.Mouse.UpAsync();
        await Expect(sample.Page.Locator(".mussel-gantt-ghost")).ToHaveCountAsync(0);

        Assert.Equal(version, await sample.VersionAsync());
        await Expect(TaskRow(sample, "pages", "sato")).ToHaveCountAsync(1);
        Assert.Equal((0, false), (await sample.AnswerCountAsync("CommitReassignAsync"), ghosts.Any(y => (y >= sato[1]) && (y <= sato[1] + sato[3]))));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task OverallocatedNamesInTheRangeAndLoadTextsWhileZoomingStayReadable(string mode)
    {
        var sample = await OpenAsync(mode);
        await sample.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        var values = await sample.Page.EvaluateAsync<string[]>(
            """
            () => {
                const probe = document.createElement('div');
                probe.style.forcedColorAdjust = 'none';
                probe.style.color = 'HighlightText';
                document.body.append(probe);
                const highlightText = getComputedStyle(probe).color;
                probe.remove();
                const cell = document.querySelector(".mussel-gantt-table .mussel-gantt-row.mussel-gantt-overallocated[data-resource='aoki'] .mussel-gantt-cell[data-col='Name']");
                cell.classList.add('mussel-gantt-range');
                const name = getComputedStyle(cell.querySelector('.mussel-gantt-text')).color;
                cell.classList.remove('mussel-gantt-range');
                const scroller = document.querySelector('.mussel-gantt-scroller');
                scroller.classList.add('mussel-gantt-zooming');
                const text = document.createElementNS('http://www.w3.org/2000/svg', 'text');
                text.setAttribute('class', 'mussel-gantt-load-text');
                text.setAttribute('x', '100');
                text.setAttribute('y', '20');
                text.textContent = '100';
                document.querySelector('.mussel-gantt-chart').append(text);
                const origin = parseFloat(getComputedStyle(text).transformOrigin.split(' ')[0]);
                const half = text.getBBox().width / 2;
                text.remove();
                scroller.classList.remove('mussel-gantt-zooming');
                return [highlightText, name, String(Math.abs(origin - half) < 0.5)];
            }
            """);

        Assert.Equal(values[0], values[1]);
        Assert.Equal("true", values[2]);
    }

    private static ILocator Person(SamplePage sample, string resource) =>
        sample.Page.Locator($".mussel-gantt-table .mussel-gantt-row.mussel-gantt-resource[data-resource='{resource}']");

    private static ILocator TaskRow(SamplePage sample, string id, string resource) =>
        sample.Page.Locator($".mussel-gantt-table .mussel-gantt-row[data-id='{id}'][data-resource='{resource}']");

    private static async Task<int> IndexAsync(ILocator row) =>
        Int32.Parse(await row.GetAttributeAsync("aria-rowindex").ConfigureAwait(true) ?? "0", CultureInfo.InvariantCulture) - 2;

    private static async Task<ILocator> BarAsync(SamplePage sample, string id, string resource) =>
        sample.Page.Locator($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'][data-row='{await IndexAsync(TaskRow(sample, id, resource)).ConfigureAwait(true)}']");

    private static async Task<int> StartAsync(SamplePage sample, string id, string resource) =>
        Int32.Parse(await (await BarAsync(sample, id, resource).ConfigureAwait(true)).GetAttributeAsync("data-start").ConfigureAwait(true) ?? "0", CultureInfo.InvariantCulture);

    private static Task<string[]> LoadAsync(SamplePage sample, string name, int day) =>
        sample.Page.EvaluateAsync<string[]>(
            """
            ([name, day]) => {
                const root = document.querySelector('.mussel-gantt');
                const x = (day - Number(root.dataset.origin)) * Number(root.dataset.dayWidth);
                const cell = [...root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-load')]
                    .find(e => e.querySelector('title').textContent.startsWith(name + '\n') && (Math.abs(Number(e.getAttribute('x')) - x) < 0.5));
                return cell ? [cell.querySelector('title').textContent, cell.getAttribute('class')] : [];
            }
            """,
            new object[] { name, day });

    private static async Task ReassignAsync(SamplePage sample, string id, string from, string to)
    {
        var version = await sample.VersionAsync().ConfigureAwait(true);
        var shape = await SamplePage.RectAsync((await BarAsync(sample, id, from).ConfigureAwait(true)).Locator(".mussel-gantt-rest").First).ConfigureAwait(true);
        var target = await SamplePage.RectAsync(Person(sample, to)).ConfigureAwait(true);
        await sample.DragAsync(X(shape), Y(shape), X(shape), target[1] + (target[3] / 2)).ConfigureAwait(true);
        await sample.WaitForSettledAsync(version).ConfigureAwait(true);
    }

    private static float X(double[] shape) => (float)(shape[0] + (shape[2] / 2));

    private static float Y(double[] shape) => (float)(shape[1] + (shape[3] / 2));

    private async Task<SamplePage> OpenAsync(string mode) =>
        opened = await app.OpenAsync("resources", ForcedMode ?? mode).ConfigureAwait(true);
}
