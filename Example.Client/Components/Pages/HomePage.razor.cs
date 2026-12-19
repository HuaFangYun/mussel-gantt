namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

public sealed partial class HomePage
{
    private const string RefusedReason = "このサンプルでは変更できません";

    private const string FailedText = "エクスポートできませんでした";

    private readonly GanttSnapshot baseline;

    private readonly Gantt gantt;

    public HomePage()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        baseline = SampleSchedules.PlannedBaseline(today);
        gantt = SampleSchedules.Planned(today, baseline);
    }

    private MusselGanttView? view;

    private string? message;

    private IReadOnlyList<GanttMarker> Markers => field ??= SampleSchedules.BasicMarkers(gantt, DateOnly.FromDateTime(DateTime.Today));

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [SupplyParameterFromQuery(Name = "scale")]
    public double? Scale { get; set; }

    [SupplyParameterFromQuery(Name = "readonly")]
    public bool ReadOnly { get; set; }

    [SupplyParameterFromQuery(Name = "commit")]
    public string? Commit { get; set; }

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    [SupplyParameterFromQuery(Name = "validation")]
    public string? Validation { get; set; }

    private GanttCommitMode CommitMode => Commit == "wait" ? GanttCommitMode.Wait : GanttCommitMode.Optimistic;

    private GanttValidationMode ValidationMode => Validation == "revert" ? GanttValidationMode.Revert : GanttValidationMode.Stay;

    private async Task OnTaskChanging(GanttTaskChangingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private async Task OnCellCommitting(GanttCellCommittingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private async Task OnTaskReordering(GanttTaskReorderingEventArgs e)
    {
        if (await RefusesAsync().ConfigureAwait(true))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private Task ExportSvgAsync() =>
        ExportAsync(static target => target.ExportSvgAsync(new GanttSvgExportOptions { EmbedFonts = true }), "gantt.svg", "image/svg+xml");

    private Task ExportImageAsync(GanttImageFormat format)
    {
        var png = format == GanttImageFormat.Png;
        var scale = Scale ?? 2;
        return ExportAsync(target => target.ExportImageAsync(new GanttImageExportOptions { Format = format, Scale = scale }), png ? "gantt.png" : "gantt.jpg", png ? "image/png" : "image/jpeg");
    }

    private async Task ExportAsync(Func<MusselGanttView, Task<GanttExportResult>> export, string name, string type)
    {
        if (view is not { } target)
        {
            return;
        }

        GanttExportResult result;
        try
        {
            result = await export(target);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            message = FailedText;
            return;
        }

        message = result.Error?.Message;
        if (result.Content is not { } content)
        {
            return;
        }

        await using (content)
        {
            using var stream = new DotNetStreamReference(content, true);
            try
            {
                await using var module = await Runtime.InvokeAsync<IJSObjectReference>("import", "./js/download.js");
                await module.InvokeVoidAsync("download", name, type, stream);
            }
            catch (JSDisconnectedException)
            {
            }
        }
    }

    private async Task<bool> RefusesAsync()
    {
        if (CommitMode == GanttCommitMode.Wait)
        {
            await Task.Delay(500).ConfigureAwait(true);
        }

        return Refuse;
    }
}
