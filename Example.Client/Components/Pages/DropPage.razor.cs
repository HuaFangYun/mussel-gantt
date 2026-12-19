namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class DropPage
{
    private const string RefusedReason = "このサンプルではドロップできません";

    private const string DefaultColor = "#2a78d6";

    private readonly Gantt gantt = SampleSchedules.Staffed(DateOnly.FromDateTime(DateTime.Today));

    private readonly List<Work> works =
    [
        new("hearing", "要件のヒアリング", 2, null),
        new("test", "テストの準備", 3, null),
        new("tuning", "性能の調整", 5, null),
        new("briefing", "社内の説明会", 0, null),
        new("vendor", "外注作業", 4, "#eb6834")
    ];

    private GanttViewMode mode = GanttViewMode.Resources;

    [SupplyParameterFromQuery(Name = "refuse")]
    public bool Refuse { get; set; }

    private void OnTaskAdding(GanttTaskAddingEventArgs e)
    {
        if (Refuse && (e.Operation == GanttOperation.Drop))
        {
            e.Cancel = true;
            e.Reason = RefusedReason;
        }
    }

    private void OnTaskAdded(GanttTaskAddedEventArgs e)
    {
        if (e.Operation == GanttOperation.Drop)
        {
            works.RemoveAll(x => x.Id == e.Value);
        }
    }

    private sealed record Work(string Id, string Name, int Duration, string? Color);
}
