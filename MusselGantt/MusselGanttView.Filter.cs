namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;

public sealed partial class MusselGanttView
{
    private Func<GanttTask, bool>? filterParameter;

    private Func<GanttTask, bool>? taskFilter;

    private HashSet<string>? filtered;

    private bool filterChanged;

    private (string? Id, int Row)? heldAnchor;

    private string? rowAnchor;

    private int anchorCount;

    [Parameter]
    public Func<GanttTask, bool>? TaskFilter { get; set; }

    [Parameter]
    public EventCallback<Func<GanttTask, bool>?> TaskFilterChanged { get; set; }

    private void UpdateFilter(bool load)
    {
        if (!load && ReferenceEquals(TaskFilter, filterParameter))
        {
            return;
        }

        if (!load && !ReferenceEquals(TaskFilter, taskFilter))
        {
            HoldAnchor();
        }

        filterParameter = TaskFilter;
        taskFilter = TaskFilter;
        ApplyFilter(Gantt.Snapshot);
        filterChanged = true;
    }

    private void ApplyFilter(GanttSnapshot target)
    {
        if (taskFilter is not { } filter)
        {
            filtered = null;
            return;
        }

        var tasks = target.Tasks;
        var kept = new bool[tasks.Length];
        for (var i = 0; i < tasks.Length; i++)
        {
            if (filter(tasks[i]))
            {
                for (var row = i; (row >= 0) && !kept[row]; row = target.ParentAt(row))
                {
                    kept[row] = true;
                }
            }
        }

        var hidden = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < tasks.Length; i++)
        {
            if (!kept[i])
            {
                hidden.Add(tasks[i].Id);
            }
        }

        filtered = hidden.Count > 0 ? hidden : null;
    }

    private Task ReapplyFilterAsync()
    {
        HoldAnchor();
        ApplyFilter(Gantt.Snapshot);
        StateHasChanged();
        return ShowFilteredAsync();
    }

    private async Task ClearFilterAsync()
    {
        HoldAnchor();
        taskFilter = null;
        filtered = null;
        if (IsBound(TaskFilterChanged, nameof(TaskFilter)))
        {
            filterParameter = null;
        }

        StateHasChanged();
        await NotifyAsync(TaskFilterChanged, null).ConfigureAwait(true);
        await ShowFilteredAsync().ConfigureAwait(true);
    }

    private async Task ShowFilteredAsync()
    {
        Prepare();
        await PruneSelectionAsync().ConfigureAwait(true);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private void HoldAnchor()
    {
        var id = Selection.ActiveTaskId;
        heldAnchor = (id, (id is not null) && (layout.AnchorOf(id) is >= 0 and var index) ? layout.Top(index) : -1);
    }

    private void PlaceAnchor()
    {
        if (heldAnchor is not { } held)
        {
            return;
        }

        heldAnchor = null;
        var row = held.Id is null ? -1 : layout.AnchorOf(held.Id);
        firstRow = Math.Max(0, row - AssumedRows);
        LastRow = Math.Max(0, row) + AssumedRows;
        anchorCount++;
        rowAnchor = String.Create(CultureInfo.InvariantCulture, $"{anchorCount} {held.Row} {(row < 0 ? -1 : layout.Top(row))}");
    }
}
