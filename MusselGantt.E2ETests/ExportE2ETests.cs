namespace MusselGantt.E2ETests;

using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed partial class ExportE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task TheSvgHoldsTheTableAndTheBarsWithTheirStylesWritten(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Cell("survey", "Duration").ClickAsync();
        await sample.Keyboard.TypeAsync("1");
        await sample.Keyboard.PressAsync("Enter");
        await sample.ShowColumnsAsync(true);
        await sample.Cell("survey", "Progress").ClickAsync();
        await sample.Keyboard.TypeAsync("50");
        await sample.Keyboard.PressAsync("Enter");
        await Expect(sample.Bar("survey").Locator("circle.mussel-gantt-late")).ToHaveCountAsync(1);

        var text = Encoding.UTF8.GetString(await DownloadAsync(sample, "export-svg", "gantt.svg"));

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\"", text, StringComparison.Ordinal);
        Assert.Contains($" xml:lang=\"{await sample.Page.EvaluateAsync<string>("() => document.documentElement.lang")}\"", text[..text.IndexOf('>', StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains(">タスク名<", text, StringComparison.Ordinal);
        Assert.Contains(">要件の整理<", text, StringComparison.Ordinal);
        Assert.Contains("rotate(45)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("inset(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<pattern", text, StringComparison.Ordinal);
        Assert.Matches("<path d=\"M[^\"]+Z\" fill=\"#[0-9A-F]{6}\"[^>]* clip-path=\"url\\(#", text);
        Assert.Matches("<g clip-path=\"url\\(#[^\"]+\\)\"><path d=\"M[^\"]+Z\" fill=\"#[0-9A-F]{6}\"[^>]* clip-path=\"url\\(#", text);
        Assert.Contains("<polyline", text, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#9A6700\"", text, StringComparison.Ordinal);
        Assert.DoesNotMatch(" (?:fill|stroke|color)=\"(?!#[0-9A-F]{6}\"|none\"|url\\(#)", text);
        Assert.DoesNotContain("dominant-baseline", text, StringComparison.Ordinal);
        Assert.Contains(">!<", text, StringComparison.Ordinal);
        Assert.Contains(">スプリント 2<", text, StringComparison.Ordinal);
        Assert.Contains(">リリース判定<", text, StringComparison.Ordinal);
        Assert.DoesNotContain("class=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<title", text, StringComparison.Ordinal);
        await Expect(sample.Page.Locator(".mussel-gantt-export")).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ImagesComeAsPngAndJpegAtTheScale(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        var svg = Encoding.UTF8.GetString(await DownloadAsync(sample, "export-svg", "gantt.svg"));
        var png = await DownloadAsync(sample, "export-png", "gantt.png");
        var jpeg = await DownloadAsync(sample, "export-jpeg", "gantt.jpg");

        var width = Int32.Parse(WidthPattern().Match(svg).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        Assert.Equal(width * 2, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
        Assert.Equal([0xFF, 0xD8, 0xFF], jpeg[..3]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnImageTooLargeForTheBrowserGivesTheReason(string mode)
    {
        var sample = await OpenAsync("?scale=100", mode);

        await sample.Page.Locator("[data-action=export] button").ClickAsync();
        await sample.Page.Locator("[data-action=export-png]").ClickAsync();

        await Expect(sample.Page.Locator(".page-message")).ToHaveTextAsync("画像が大きすぎるため、ブラウザーで描画できません");
        await Expect(sample.Page.Locator(".mussel-gantt-export")).ToHaveCountAsync(0);
    }

    [GeneratedRegex("^<svg[^>]* width=\"([0-9]+)\"")]
    private static partial Regex WidthPattern();

    private static async Task<byte[]> DownloadAsync(SamplePage sample, string action, string name)
    {
        await sample.Page.Locator("[data-action=export] button").ClickAsync().ConfigureAwait(true);
        var download = await sample.Page.RunAndWaitForDownloadAsync(() => sample.Page.Locator($"[data-action={action}]").ClickAsync()).ConfigureAwait(true);
        Assert.Equal(name, download.SuggestedFilename);
        var path = await download.PathAsync().ConfigureAwait(true);
        return await File.ReadAllBytesAsync(path).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync(path, ForcedMode ?? mode).ConfigureAwait(true);
}
