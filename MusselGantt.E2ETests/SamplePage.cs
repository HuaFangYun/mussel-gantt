namespace MusselGantt.E2ETests;

using System.Collections.Concurrent;
using System.Text.Json;

public sealed class SamplePage(IBrowserContext context, IPage page, Func<string> appLog) : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> events = new();

    private ICDPSession? touchSession;

    public IPage Page => page;

    public IKeyboard Keyboard => page.Keyboard;

    public IMouse Mouse => page.Mouse;

    public ILocator Root => page.Locator(".mussel-gantt");

    public ILocator Scroller => page.Locator(".mussel-gantt-scroller");

    public ILocator Table => page.Locator(".mussel-gantt-table");

    public ILocator Body => page.Locator(".mussel-gantt-body");

    public ILocator Splitter => page.Locator(".mussel-gantt-splitter");

    public ILocator Rows => page.Locator(".mussel-gantt-table .mussel-gantt-row[data-id]");

    public ILocator Row(string id) => page.Locator($".mussel-gantt-table .mussel-gantt-row[data-id='{id}']");

    public ILocator Cell(string id, string column) => Row(id).Locator($".mussel-gantt-cell[data-col='{column}']");

    public ILocator Bar(string id) => page.Locator($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}']");

    public ILocator Toggle(string id) => Row(id).Locator(".mussel-gantt-toggle");

    public ILocator ColumnHeader(string column) => page.Locator($".mussel-gantt-colhead[data-col='{column}']");

    public ILocator LowerLabels => page.Locator(".mussel-gantt-lower text");

    public async Task TouchAsync(string type, params (double X, double Y)[] points)
    {
        var session = touchSession ??= await context.NewCDPSessionAsync(page).ConfigureAwait(false);
        await SendTouchAsync(session, type, points).ConfigureAwait(false);
    }

    public async Task SwipeAsync(double fromX, double fromY, double toX, double toY, int steps = 10, int hold = 0)
    {
        var session = touchSession ??= await context.NewCDPSessionAsync(page).ConfigureAwait(false);
        var press = SendTouchAsync(session, "touchStart", (fromX, fromY));
        if (hold > 0)
        {
            await press.ConfigureAwait(false);
            await page.WaitForTimeoutAsync(hold).ConfigureAwait(false);
        }

        for (var i = 1; i <= steps; i++)
        {
            await Task.WhenAll(press, SendTouchAsync(session, "touchMove", (fromX + ((toX - fromX) * i / steps), fromY + ((toY - fromY) * i / steps)))).ConfigureAwait(false);
            await page.WaitForTimeoutAsync(16).ConfigureAwait(false);
        }

        await Task.WhenAll(press, SendTouchAsync(session, "touchEnd")).ConfigureAwait(false);
    }

    public ILocator MenuItem(string label) => page.Locator(".mussel-gantt-menu-item", new() { HasText = label });

    public ILocator Sink => page.Locator(".mussel-gantt-sink");

    public ILocator Reason => page.Locator(".mussel-gantt-reason");

    public ILocator PopupItems => page.Locator(".mussel-gantt-popup .mussel-gantt-popup-item");

    public ILocator ActiveCell(string id, string column) => Row(id).Locator($".mussel-gantt-cell.mussel-gantt-active[data-col='{column}']");

    public Task ShowColumnsAsync(bool last) =>
        page.WaitForFunctionAsync(
            """
            last => {
                const bar = document.querySelector('.mussel-gantt-tablebar');
                bar.scrollLeft = last ? bar.scrollWidth : 0;
                const clip = document.querySelector('.mussel-gantt-corner .mussel-gantt-flowclip').getBoundingClientRect();
                const heads = document.querySelectorAll('.mussel-gantt-corner .mussel-gantt-flow .mussel-gantt-colhead');
                const head = heads[last ? heads.length - 1 : 0].getBoundingClientRect();
                return last ? (head.right <= clip.right + 0.5) : (head.left >= clip.left - 0.5);
            }
            """,
            last);

    public Task PasteAsync(string text) =>
        page.EvaluateAsync(
            "text => { const data = new DataTransfer(); data.setData('text/plain', text); document.querySelector('.mussel-gantt-sink').dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true })); }",
            text);

    public Task<string> CopyAsync(bool cut = false) =>
        page.EvaluateAsync<string>(
            "type => { const data = new DataTransfer(); document.querySelector('.mussel-gantt-sink').dispatchEvent(new ClipboardEvent(type, { clipboardData: data, bubbles: true, cancelable: true })); return data.getData('text/plain'); }",
            cut ? "cut" : "copy");

    public async Task<int> DayAsync(string id, string name) =>
        Int32.Parse(await Bar(id).GetAttributeAsync($"data-{name}").ConfigureAwait(false) ?? "0", CultureInfo.InvariantCulture);

    public Task<double[]> ShapeAsync(string id) => RectAsync(Bar(id).Locator(".mussel-gantt-rest, .mussel-gantt-diamond").First);

    public async Task RevealAsync(string id)
    {
        var start = await DayAsync(id, "start").ConfigureAwait(false);
        var origin = await NumberAsync("origin").ConfigureAwait(false);
        var width = await NumberAsync("day-width").ConfigureAwait(false);
        var scroll = await ScrollAsync().ConfigureAwait(false);
        await ScrollToAsync(Math.Max(0, ((start - origin) * width) - 160), scroll[1]).ConfigureAwait(false);
        await WaitForWindowAsync().ConfigureAwait(false);
    }

    public async Task<double[]> NearAnEdgeAsync(string id, bool right)
    {
        await RevealAsync(id).ConfigureAwait(false);
        var shape = await ShapeAsync(id).ConfigureAwait(false);
        var scroll = await ScrollAsync().ConfigureAwait(false);
        var scroller = await RectAsync(Scroller).ConfigureAwait(false);
        var table = await Table.EvaluateAsync<double>("e => e.offsetWidth").ConfigureAwait(false);
        var edge = right ? scroller[0] + scroll[2] - 15 : scroller[0] + table + 15;
        await ScrollToAsync(scroll[0] + (shape[0] + (shape[2] / 2)) - edge, scroll[1]).ConfigureAwait(false);
        await WaitForWindowAsync().ConfigureAwait(false);
        return await ShapeAsync(id).ConfigureAwait(false);
    }

    public async Task DragAsync(double fromX, double fromY, double toX, double toY, int steps = 10)
    {
        await Mouse.MoveAsync((float)fromX, (float)fromY).ConfigureAwait(false);
        await Mouse.DownAsync().ConfigureAwait(false);
        await Mouse.MoveAsync((float)toX, (float)toY, new() { Steps = steps }).ConfigureAwait(false);
        await Mouse.UpAsync().ConfigureAwait(false);
    }

    public Task<double[]> LinkPointAsync(string from, string to) =>
        page.EvaluateAsync<double[]>(
            """
            ([from, to]) => {
                const path = document.querySelector(`.mussel-gantt-chart .mussel-gantt-link[data-from="${from}"][data-to="${to}"]`);
                const chart = document.querySelector('.mussel-gantt-chart').getBoundingClientRect();
                const items = path.getAttribute('d').match(/[MHV]\s*-?[\d.]+(\s+-?[\d.]+)?/g);
                const points = [];
                let x = 0;
                let y = 0;
                for (const item of items) {
                    const values = item.slice(1).trim().split(/\s+/).map(Number);
                    if (item[0] === 'M') {
                        [x, y] = values;
                    } else if (item[0] === 'H') {
                        x = values[0];
                    } else {
                        y = values[0];
                    }

                    points.push([x, y]);
                }

                let best = [points[0], points[1]];
                for (let i = 1; i < points.length; i++) {
                    if ((points[i][0] === points[i - 1][0]) && (Math.abs(points[i][1] - points[i - 1][1]) > Math.abs(best[1][1] - best[0][1]))) {
                        best = [points[i - 1], points[i]];
                    }
                }

                const start = points[0];
                const end = points[points.length - 1];
                return [chart.x + best[0][0], chart.y + ((best[0][1] + best[1][1]) / 2), chart.x + start[0], chart.y + start[1], chart.x + end[0], chart.y + end[1]];
            }
            """,
            new[] { from, to });

    public Task HoldAnswersAsync(params string[] names) =>
        page.EvaluateAsync(
            """
            names => {
                const proto = DotNet.DotNetObject.prototype;
                const invoke = proto.invokeMethodAsync;
                window.held = [];
                window.answers = [];
                proto.invokeMethodAsync = function (name, ...args) {
                    const answer = invoke.call(this, name, ...args);
                    answer.then(value => window.answers.push({ name, value }), () => { });
                    if (!names.includes(name)) {
                        return answer;
                    }

                    window.bridge = this;
                    return new Promise((resolve, reject) => window.held.push(() => answer.then(resolve, reject)));
                };
            }
            """,
            names);

    public Task WaitForHeldAsync(int count) =>
        page.WaitForFunctionAsync("count => window.held.length === count", count, new() { Timeout = 10_000 });

    public Task ReleaseAnswerAsync() =>
        page.EvaluateAsync("() => { window.held.shift()(); return new Promise(resolve => setTimeout(resolve, 0)); }");

    public Task WaitForAnswerAsync(string name) =>
        page.WaitForFunctionAsync("name => window.answers.some(x => x.name === name)", name, new() { Timeout = 10_000 });

    public async Task<JsonElement> AnswerAsync(string name)
    {
        await WaitForAnswerAsync(name).ConfigureAwait(false);
        return await page.EvaluateAsync<JsonElement>("name => window.answers.find(x => x.name === name).value", name).ConfigureAwait(false);
    }

    public Task<int> AnswerCountAsync(string name) => page.EvaluateAsync<int>("name => window.answers.filter(x => x.name === name).length", name);

    public Task WaitForSettledAsync(long version) =>
        page.WaitForFunctionAsync(
            "version => (Number(document.querySelector('.mussel-gantt').dataset.version) > version) && !document.querySelector('.mussel-gantt-ghost')",
            version,
            new() { Timeout = 10_000 });

    public Task<long> VersionAsync() => page.EvaluateAsync<long>("() => Number(document.querySelector('.mussel-gantt').dataset.version)");

    public void Watch()
    {
        page.Console += (_, m) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} console {m.Type}: {m.Text}");
        page.PageError += (_, e) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} pageerror: {e}");
        page.RequestFailed += (_, r) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} requestfailed: {r.Url} {r.Failure}");
        page.FrameNavigated += (_, f) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} navigated: {f.Url}");
    }

    public Task WaitForGanttAsync() =>
        page.WaitForFunctionAsync(
            "() => { const roots = document.querySelectorAll('.mussel-gantt, .mussel-gantt-drag-source'); return (roots.length > 0) && [...roots].every((root) => root.hasAttribute('data-attached')); }",
            null,
            new() { Timeout = 30_000 });

    public Task<string?> DataAsync(string name) => Root.GetAttributeAsync($"data-{name}");

    public async Task<double> NumberAsync(string name) => Double.Parse(await DataAsync(name).ConfigureAwait(false) ?? "0", CultureInfo.InvariantCulture);

    public static Task<double[]> RectAsync(ILocator target) =>
        target.EvaluateAsync<double[]>("e => { const b = e.getBoundingClientRect(); return [b.x, b.y, b.width, b.height]; }");

    public Task ScrollToAsync(double left, double top) =>
        page.EvaluateAsync("([left, top]) => { const s = document.querySelector('.mussel-gantt-scroller'); s.scrollLeft = left; s.scrollTop = top; }", new[] { left, top });

    public Task<double[]> ScrollAsync() =>
        page.EvaluateAsync<double[]>("() => { const s = document.querySelector('.mussel-gantt-scroller'); return [s.scrollLeft, s.scrollTop, s.clientWidth, s.clientHeight]; }");

    public Task WaitForWindowAsync() =>
        page.WaitForFunctionAsync(
            """
            () => {
                const root = document.querySelector('.mussel-gantt');
                const s = root.querySelector('.mussel-gantt-scroller');
                const d = root.dataset;
                const rowHeight = Number(d.rowHeight);
                const dayWidth = Number(d.dayWidth);
                const table = root.querySelector('.mussel-gantt-table')?.offsetWidth ?? 0;
                const first = Math.floor(s.scrollTop / rowHeight);
                const last = Math.min(Number(d.rows) - 1, Math.ceil((s.scrollTop + s.clientHeight - (rowHeight * 2)) / rowHeight) - 1);
                const dayFirst = Math.floor(s.scrollLeft / dayWidth);
                const dayLast = Math.min(Number(d.days) - 1, Math.ceil((s.scrollLeft + s.clientWidth - table) / dayWidth) - 1);
                return (Number(d.first) <= first) && (Number(d.last) >= last) && (Number(d.firstDay) <= dayFirst) && (Number(d.lastDay) >= dayLast);
            }
            """,
            null,
            new() { Timeout = 10_000 });

    public ValueTask DisposeAsync() => CloseAsync(TestContext.Current.TestState?.Result == TestResult.Failed);

    public async ValueTask CloseAsync(bool failed)
    {
        try
        {
            if (failed && (Environment.GetEnvironmentVariable("MUSSELGANTT_E2E_DUMP") is { Length: > 0 } folder))
            {
                await DumpAsync(folder).ConfigureAwait(false);
            }
        }
        finally
        {
            await context.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static Task<JsonElement?> SendTouchAsync(ICDPSession session, string type, params (double X, double Y)[] points) =>
        session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> { ["type"] = type, ["touchPoints"] = points.Select(static (x, i) => new Dictionary<string, object> { ["x"] = x.X, ["y"] = x.Y, ["id"] = i }).ToArray() });

    private async Task DumpAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var name = String.Concat((TestContext.Current.Test?.TestDisplayName ?? "test").Select(static x => Char.IsAsciiLetterOrDigit(x) ? x : '_'));
        string state;
        try
        {
            var data = await page.EvaluateAsync<JsonElement>(
                """
                () => {
                    const root = document.querySelector('.mussel-gantt');
                    const s = root?.querySelector('.mussel-gantt-scroller');
                    const error = document.getElementById('blazor-error-ui');
                    return {
                        url: location.href,
                        attached: root?.hasAttribute('data-attached'),
                        data: root ? { ...root.dataset } : null,
                        scroll: s ? [s.scrollLeft, s.scrollTop, s.clientWidth, s.clientHeight] : null,
                        rows: root?.querySelectorAll('.mussel-gantt-row').length,
                        bars: root?.querySelectorAll('.mussel-gantt-task').length,
                        errorUi: error ? getComputedStyle(error).display : null
                    };
                }
                """).ConfigureAwait(false);
            state = data.GetRawText();
        }
        catch (PlaywrightException e)
        {
            state = e.Message;
        }

        try
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name + ".png") }).ConfigureAwait(false);
        }
        catch (Exception e) when (e is PlaywrightException or TimeoutException)
        {
            state += $"{Environment.NewLine}screenshot: {e.Message}";
        }

        await File.WriteAllTextAsync(Path.Combine(folder, name + ".txt"), $"{state}{Environment.NewLine}{String.Join(Environment.NewLine, events)}{Environment.NewLine}--- app{Environment.NewLine}{appLog()}").ConfigureAwait(false);
    }
}
