namespace MusselGantt.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class InputE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TypingCommitsAndEnterAfterTabReturnsToTheFirstColumn(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Cell("api", "Name").ClickAsync();
        await Expect(sample.Sink).ToHaveAttributeAsync("aria-label", "セルの入力");
        await sample.Keyboard.InsertTextAsync("API の実装");
        await sample.Keyboard.PressAsync("Tab");
        await sample.Keyboard.TypeAsync("5");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API の実装");
        await Expect(sample.Cell("api", "Duration")).ToHaveTextAsync("5日");
        await Expect(sample.ActiveCell("join", "Name")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheEmptyRowAddsATaskAndKeepsTheKeysTypedWhileItWaits(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ScrollToAsync(0, 100_000);
        await sample.WaitForWindowAsync();

        await sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new .mussel-gantt-cell[data-col='Name']").ClickAsync();
        await sample.Keyboard.InsertTextAsync("新しい作業");
        await sample.Keyboard.PressAsync("Tab");
        await sample.Keyboard.TypeAsync("3");
        await sample.Keyboard.PressAsync("Enter");

        var added = sample.Rows.Filter(new() { HasText = "新しい作業" });
        await Expect(added.Locator(".mussel-gantt-cell[data-col='Duration']")).ToHaveTextAsync("3日");
        await Expect(sample.Page.Locator(".mussel-gantt-row.mussel-gantt-new .mussel-gantt-cell.mussel-gantt-active[data-col='Name']")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task F2AndDoubleClickEditTheTextAndEscapeCancels(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        await sample.Cell("api", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("F2");
        await Expect(sample.Sink).ToHaveValueAsync("API 作成");
        await sample.Keyboard.TypeAsync("X");
        await Expect(sample.Sink).ToHaveValueAsync("API 作成X");
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API 作成");
        await sample.Cell("api", "Duration").DblClickAsync();

        await Expect(sample.Sink).ToHaveValueAsync("6日");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AValueThatCannotBeReadStaysInTheCellWithTheReason(string mode)
    {
        var sample = await OpenAsync("?commit=wait", mode);

        await sample.Cell("api", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("abc");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Reason).ToHaveTextAsync("「abc」を読み取れません");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-invalid")).ToHaveCountAsync(1);
        await Expect(sample.Sink).ToHaveValueAsync("abc");
        await Expect(sample.ActiveCell("api", "Duration")).ToHaveCountAsync(1);
        await sample.Keyboard.PressAsync("Escape");
        await Expect(sample.Reason).ToHaveCountAsync(0);
        await Expect(sample.Cell("api", "Duration")).ToHaveTextAsync("6日");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task RevertMovesOnWithTheOldValueAndTheReason(string mode)
    {
        var sample = await OpenAsync("?commit=wait&validation=revert", mode);

        await sample.Cell("api", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("abc");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Reason).ToHaveTextAsync("「abc」を読み取れません");
        await Expect(sample.ActiveCell("join", "Duration")).ToHaveCountAsync(1);
        await Expect(sample.Cell("api", "Duration")).ToHaveTextAsync("6日");
        await sample.Keyboard.PressAsync("ArrowDown");
        await Expect(sample.Reason).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CellsTheAppRefusesComeBackWithTheReason(string mode)
    {
        var sample = await OpenAsync("?refuse=true", mode);

        await sample.Cell("api", "Name").ClickAsync();
        await sample.Keyboard.TypeAsync("x");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Reason).ToHaveTextAsync("このサンプルでは変更できません");
        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API 作成");
        await Expect(sample.Page.Locator(".mussel-gantt-pending-cell")).ToHaveCountAsync(0);
        await Expect(sample.ActiveCell("join", "Name")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task PastingFillsFromTheActiveCellAndAddsRowsBelow(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ScrollToAsync(0, 100_000);
        await sample.WaitForWindowAsync();

        await sample.Cell("launch", "Name").ClickAsync();
        await sample.PasteAsync("公開の日\r\n追加1\t2\r\n追加2\tx\r\n");

        await Expect(sample.Cell("launch", "Name")).ToHaveTextAsync("公開の日");
        await Expect(sample.Rows.Filter(new() { HasText = "追加1" }).Locator(".mussel-gantt-cell[data-col='Duration']")).ToHaveTextAsync("2日");
        await Expect(sample.Rows.Filter(new() { HasText = "追加2" })).ToHaveCountAsync(1);
        await Expect(sample.Reason).ToHaveTextAsync("1 個のセルを読み取れませんでした");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CtrlDCopiesTheFirstRowAndCtrlEnterFillsTheRange(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ShowColumnsAsync(true);

        await sample.Cell("pages", "Progress").ClickAsync();
        await sample.Cell("join", "Progress").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await sample.Keyboard.PressAsync("Control+d");
        await Expect(sample.Cell("api", "Progress").Locator(".mussel-gantt-percent")).ToHaveTextAsync("10%");
        await Expect(sample.Cell("join", "Progress").Locator(".mussel-gantt-percent")).ToHaveTextAsync("10%");
        await sample.ShowColumnsAsync(false);
        await sample.Cell("api", "Name").ClickAsync();
        await sample.Cell("join", "Name").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await sample.Keyboard.InsertTextAsync("作業");
        await sample.Keyboard.PressAsync("Control+Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("作業");
        await Expect(sample.Cell("join", "Name")).ToHaveTextAsync("作業");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CopyGivesTheCellsAndDeleteClearsThem(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.ShowColumnsAsync(true);

        await sample.Cell("api", "Resources").ClickAsync();
        await sample.Cell("join", "Resources").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        var copied = await sample.CopyAsync();
        await sample.Keyboard.PressAsync("Delete");

        Assert.Equal("田中\r\n青木\r\n", copied);
        await Expect(sample.Cell("api", "Resources")).ToHaveTextAsync(string.Empty);
        await Expect(sample.Cell("join", "Resources")).ToHaveTextAsync(string.Empty);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheCalendarPicksADayWithTheKeys(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var start = Int32.Parse(await sample.Cell("fix", "Start").GetAttributeAsync("data-day") ?? "0", CultureInfo.InvariantCulture);

        await sample.Cell("fix", "Start").ClickAsync();
        await sample.Keyboard.PressAsync("F2");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(1);
        await Expect(sample.Page.Locator(".mussel-gantt-popup")).ToHaveCountAsync(0);
        await sample.Keyboard.PressAsync("Escape");
        await sample.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(sample.Page.Locator(".mussel-gantt-popup-calendar .mussel-gantt-popup-focus")).ToHaveAttributeAsync("data-day", start.ToString(CultureInfo.InvariantCulture));
        await sample.Keyboard.PressAsync("ArrowDown");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("fix", "Start")).ToHaveAttributeAsync("data-day", (start + 7).ToString(CultureInfo.InvariantCulture));
        await Expect(sample.ActiveCell("prepare", "Start")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheModeListFiltersAsYouType(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Cell("fix", "Name").ClickAsync(new() { Button = MouseButton.Right });
        await sample.MenuItem("「タスクモード」を表示").ClickAsync();
        await Expect(sample.ColumnHeader("Mode")).ToHaveCountAsync(1);
        await sample.ShowColumnsAsync(true);

        await sample.Cell("fix", "Mode").ClickAsync();
        await sample.Keyboard.InsertTextAsync("手");
        await Expect(sample.PopupItems).ToHaveTextAsync(["手動スケジュール"]);
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("fix", "Mode").Locator(".mussel-gantt-pin")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task CompositionStartsTheInputAndStaysUntilItIsConfirmed(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var cdp = await sample.Page.Context.NewCDPSessionAsync(sample.Page);

        await sample.Cell("api", "Name").ClickAsync();
        await cdp.SendAsync("Input.imeSetComposition", new Dictionary<string, object> { ["text"] = "にほん", ["selectionStart"] = 3, ["selectionEnd"] = 3 });
        await Expect(sample.Sink).ToHaveValueAsync("にほん");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(1);
        await cdp.SendAsync("Input.insertText", new Dictionary<string, object> { ["text"] = "日本" });
        await Expect(sample.Sink).ToHaveValueAsync("日本");
        await sample.Page.WaitForTimeoutAsync(200);
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("日本");
        await Expect(sample.ActiveCell("join", "Name")).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ReadOnlyViewsCopyButDoNotEdit(string mode)
    {
        var sample = await OpenAsync("?readonly=true", mode);

        await sample.Cell("api", "Name").ClickAsync();
        await sample.Keyboard.TypeAsync("x");
        await sample.Keyboard.PressAsync("F2");
        await Expect(sample.Page.Locator(".mussel-gantt-sink.mussel-gantt-editing")).ToHaveCountAsync(0);
        await Expect(sample.Sink).ToHaveValueAsync(string.Empty);
        await sample.ShowColumnsAsync(true);
        await sample.Cell("api", "Resources").ClickAsync();

        Assert.Equal("田中\r\n", await sample.CopyAsync());
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task KeysTypedAsSoonAsTheViewIsAttachedEditTheCell(string mode)
    {
        var sample = opened = await app.OpenBlankAsync();
        await sample.Page.AddInitScriptAsync(
            """
            new MutationObserver((records, observer) => {
                const root = document.querySelector('.mussel-gantt[data-attached]');
                if (!root) {
                    return;
                }

                observer.disconnect();
                const cell = root.querySelector('.mussel-gantt-row[data-id="api"] .mussel-gantt-cell[data-col="Name"]');
                cell.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0, pointerType: 'mouse' }));
                document.execCommand('insertText', false, 'API の実装');
            }).observe(document, { subtree: true, attributeFilter: ['data-attached'] });
            """);
        await sample.Page.GotoAsync($"{app.BaseAddress}render-mode/{ForcedMode ?? mode}?redirect=%2F");
        await sample.WaitForGanttAsync();

        await Expect(sample.Sink).ToHaveValueAsync("API の実装");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API の実装");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheCellChosenWhileTheViewIsReadOnlyTakesTheKeysOnceTheViewIsEditable(string mode)
    {
        var sample = await OpenAsync("?readonly=true", mode);
        await sample.Cell("api", "Name").ClickAsync();
        await sample.Root.EvaluateAsync("root => { root.kept = true; }");

        await sample.Page.EvaluateAsync("() => Blazor.navigateTo('/?readonly=false')");
        await Expect(sample.Sink).ToHaveJSPropertyAsync("readOnly", false);
        Assert.True(await sample.Root.EvaluateAsync<bool>("root => root.kept === true"));
        await sample.Keyboard.InsertTextAsync("API の実装");
        await sample.Keyboard.PressAsync("Enter");

        await Expect(sample.Cell("api", "Name")).ToHaveTextAsync("API の実装");
    }

    [Fact]
    public async Task ClearingARangeThatACollapseOvertookIsRefusedAndClearsNoOtherTask()
    {
        var sample = await OpenAsync(string.Empty, "server");

        await sample.Cell("pages", "Name").ClickAsync();
        await sample.Cell("api", "Name").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await sample.HoldAnswersAsync();
        await sample.Page.EvaluateAsync(
            """
            () => {
                document.querySelector('.mussel-gantt-table [data-toggle="plan"]').click();
                document.querySelector('.mussel-gantt-sink').dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete', code: 'Delete', bubbles: true, cancelable: true }));
            }
            """);
        var answer = await sample.AnswerAsync("ClearCellsAsync");

        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(Name(sample, "test")).ToHaveTextAsync("テスト");
        await Expect(Name(sample, "accept")).ToHaveTextAsync("受け入れテスト");
        Assert.False(answer.GetProperty("accepted").GetBoolean());
        await Expect(sample.Reason).ToHaveTextAsync("スケジュールが変更されました。再実行してください");
        await Expect(Name(sample, "pages")).ToHaveTextAsync("画面作成");
        await Expect(Name(sample, "api")).ToHaveTextAsync("API 作成");
    }

    [Fact]
    public async Task DeletingRowsThatACollapseOvertookIsRefusedAndDeletesNoOtherTask()
    {
        var sample = await OpenAsync(string.Empty, "server");

        await sample.Cell("pages", "Number").ClickAsync();
        await sample.Cell("api", "Number").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await sample.HoldAnswersAsync();
        await sample.Page.EvaluateAsync(
            """
            () => {
                document.querySelector('.mussel-gantt-table [data-toggle="plan"]').click();
                document.querySelector('.mussel-gantt-sink').dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete', code: 'Delete', bubbles: true, cancelable: true }));
            }
            """);
        await sample.WaitForAnswerAsync("ExecuteCommandAsync");

        await Expect(sample.Row("needs")).ToHaveCountAsync(0);
        await Expect(sample.Reason).ToHaveTextAsync("スケジュールが変更されました。再実行してください");
        Assert.Equal((1, 1, 1, 1), (await sample.Row("test").CountAsync(), await sample.Row("accept").CountAsync(), await sample.Row("pages").CountAsync(), await sample.Row("api").CountAsync()));
    }

    [Fact]
    public async Task CopyingCellsThatACollapseOvertookIsRefusedAndCopiesNothing()
    {
        var sample = await OpenAsync("large", "server");

        await sample.Cell("p0g0t0", "Name").ClickAsync();
        await sample.Keyboard.PressAsync("Control+Shift+End");
        await sample.HoldAnswersAsync();
        var stamp = await sample.NumberAsync("row-stamp");
        await sample.Page.EvaluateAsync(
            """
            () => {
                window.copied = [];
                navigator.clipboard.writeText = text => {
                    window.copied.push(text);
                    return Promise.resolve();
                };
                document.querySelector('.mussel-gantt-table [data-toggle]').click();
                document.querySelector('.mussel-gantt-sink').dispatchEvent(new ClipboardEvent('copy', { clipboardData: new DataTransfer(), bubbles: true, cancelable: true }));
            }
            """);
        await sample.WaitForAnswerAsync("CopyCellsAsync");

        await Expect(sample.Reason).ToHaveTextAsync("スケジュールが変更されました。再実行してください");
        Assert.Equal(0, await sample.Page.EvaluateAsync<int>("() => window.copied.length"));
        await sample.Page.WaitForFunctionAsync("stamp => Number(document.querySelector('.mussel-gantt').dataset.rowStamp) !== stamp", stamp);
        await sample.CopyAsync();
        await sample.Page.WaitForFunctionAsync("() => (window.copied.length === 1) && (window.copied[0].length > 0)");
    }

    private static ILocator Name(SamplePage sample, string id) => sample.Cell(id, "Name").Locator(".mussel-gantt-text");

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
