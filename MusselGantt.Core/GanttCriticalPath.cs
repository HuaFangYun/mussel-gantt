namespace MusselGantt;

using System.Collections.Immutable;

public sealed class GanttCriticalPath
{
    internal GanttCriticalPath()
    {
    }

    public ImmutableArray<GanttTask> Tasks { get; init; } = [];

    public ImmutableArray<GanttDependency> Dependencies { get; init; } = [];

    internal GanttSnapshot? Snapshot { get; init; }

    internal ImmutableArray<double?> Slack { get; init; } = [];

    internal ImmutableArray<DateTime?> LateFinish { get; init; } = [];

    public double? GetSlack(string taskId)
    {
        var row = Snapshot?.RowOf(taskId) ?? -1;
        return row >= 0 ? Slack[row] : null;
    }

    public DateTime? GetLateFinish(string taskId)
    {
        var row = Snapshot?.RowOf(taskId) ?? -1;
        return row >= 0 ? LateFinish[row] : null;
    }
}
