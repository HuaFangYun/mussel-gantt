namespace MusselGantt.Internal;

internal sealed class ResourceRows : IRowOrder
{
    private readonly GanttSnapshot snapshot;

    private readonly RowOptions options;

    private readonly Dictionary<string, int> indexes;

    private readonly List<int> rows = [];

    private readonly List<int> resources = [];

    private readonly List<int> levels = [];

    private readonly List<bool> parents = [];

    private readonly List<int> tops = [0];

    private readonly int[] anchors;

    private readonly Dictionary<int, (int Row, int Lane)[]> lanes = [];

    private readonly HashSet<int> stacked = [];

    private readonly HashSet<int> hiddenRows = [];

    private readonly Dictionary<int, int> hiddenAnchors = [];

    private readonly Dictionary<int, int> stackedAnchors = [];

    public ResourceRows(GanttSnapshot snapshot, RowOptions options)
    {
        this.snapshot = snapshot;
        this.options = options;
        anchors = new int[snapshot.Tasks.Length];
        Array.Fill(anchors, -1);
        indexes = new Dictionary<string, int>(snapshot.Resources.Length, StringComparer.Ordinal);
        for (var i = 0; i < snapshot.Resources.Length; i++)
        {
            indexes[snapshot.Resources[i].Id] = i;
        }

        if (options.Total)
        {
            Add(RowLayout.TotalRow, -1, 0, false, 1);
        }

        foreach (var resource in snapshot.Resources)
        {
            if ((resource.ParentId is null) || (snapshot.FindResource(resource.ParentId) is null))
            {
                AddResource(resource);
            }
        }

        AddUnassigned();
        AnchorHidden();
    }

    public int Count => rows.Count;

    public int FilteredCount => hiddenRows.Count;

    public bool Uniform => tops[^1] == rows.Count;

    public int TotalUnits => tops[^1];

    public int this[int index] => rows[index];

    public int AnchorOf(int taskRow) => anchors[taskRow];

    public int ResourceAt(int index) => resources[index];

    public int LevelAt(int index) => levels[index];

    public bool IsParentAt(int index) => parents[index];

    public int Top(int index) => tops[index];

    public int UnitsAt(int index) => tops[index + 1] - tops[index];

    public bool IsStacked(int taskRow) => stacked.Contains(taskRow);

    public IReadOnlyList<(int Row, int Lane)> LanesAt(int index) => lanes.TryGetValue(index, out var found) ? found : [];

    public int IndexAtUnit(int unit)
    {
        var low = 0;
        var high = rows.Count - 1;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (tops[middle] <= unit)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    public bool IsFor(GanttSnapshot next, IReadOnlyList<int> differing)
    {
        if (!ReferenceEquals(next.Index.Rows, snapshot.Index.Rows) || (next.Resources != snapshot.Resources))
        {
            return false;
        }

        foreach (var slot in differing)
        {
            if (next.RowOf(slot) is not (>= 0 and var row))
            {
                continue;
            }

            var (before, after) = (snapshot.Tasks[row], next.Tasks[row]);
            if (!before.Assignments.Select(static x => x.ResourceId).SequenceEqual(after.Assignments.Select(static x => x.ResourceId), StringComparer.Ordinal) || (stacked.Contains(row) && (SpanOf(before) != SpanOf(after))))
            {
                return false;
            }
        }

        return true;
    }

    private void Add(int row, int resource, int level, bool parent, int units)
    {
        rows.Add(row);
        resources.Add(resource);
        levels.Add(level);
        parents.Add(parent);
        tops.Add(tops[^1] + units);
    }

    private void AddResource(GanttResource root)
    {
        var stack = new Stack<(GanttResource Resource, int Level)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            var (resource, level) = stack.Pop();
            var resourceIndex = indexes[resource.Id];
            var tasks = Shown(snapshot.AssignedRowsOf(resource.Id).Select(static x => x.Row));
            var children = snapshot.GetChildResources(resource.Id);
            var parent = (tasks.Count > 0) || !children.IsEmpty;
            var index = rows.Count;
            if (!parent || !options.Collapsed.Contains(resource.Id))
            {
                Add(RowLayout.ResourceRow, resourceIndex, level, parent, 1);
                AddTasks(tasks, resourceIndex, level + 1);
                for (var i = children.Length - 1; i >= 0; i--)
                {
                    stack.Push((children[i], level + 1));
                }

                continue;
            }

            var units = 1;
            if (children.IsEmpty)
            {
                var placed = Stack(tasks);
                lanes[index] = placed;
                foreach (var (row, _) in placed)
                {
                    stackedAnchors.TryAdd(row, index);
                    stacked.Add(row);
                }

                units = Math.Max(1, placed.Length == 0 ? 1 : placed.Max(static x => x.Lane) + 1);
            }

            Add(RowLayout.ResourceRow, resourceIndex, level, true, units);
            Hide(resource, index);
        }
    }

    private void AnchorHidden()
    {
        foreach (var (row, index) in stackedAnchors)
        {
            if (anchors[row] < 0)
            {
                anchors[row] = index;
            }
        }

        foreach (var (row, index) in hiddenAnchors)
        {
            if (anchors[row] < 0)
            {
                anchors[row] = index;
            }
        }
    }

    private void AddUnassigned()
    {
        Add(RowLayout.UnassignedRow, -1, 0, false, 1);
        var tasks = new List<int>();
        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            if ((snapshot.SizeAt(row) == 1) && !snapshot.Tasks[row].Assignments.Any(x => indexes.ContainsKey(x.ResourceId)))
            {
                tasks.Add(row);
            }
        }

        AddTasks(Shown(tasks), -1, 1);
    }

    private void AddTasks(List<int> tasks, int resource, int level)
    {
        foreach (var row in tasks)
        {
            if (anchors[row] < 0)
            {
                anchors[row] = rows.Count;
            }

            Add(row, resource, level, false, 1);
        }
    }

    private void Hide(GanttResource resource, int index)
    {
        var stack = new Stack<GanttResource>();
        stack.Push(resource);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            foreach (var row in Shown(snapshot.AssignedRowsOf(current.Id).Select(static x => x.Row)))
            {
                hiddenAnchors.TryAdd(row, index);
            }

            var children = snapshot.GetChildResources(current.Id);
            for (var i = children.Length - 1; i >= 0; i--)
            {
                stack.Push(children[i]);
            }
        }
    }

    private List<int> Shown(IEnumerable<int> candidates)
    {
        var shown = new List<int>();
        foreach (var row in candidates)
        {
            if ((options.Filtered is { } filtered) && filtered.Contains(snapshot.Tasks[row].Id))
            {
                hiddenRows.Add(row);
                continue;
            }

            shown.Add(row);
        }

        return shown;
    }

    private (int Row, int Lane)[] Stack(List<int> tasks)
    {
        var spans = new List<(int Row, long Start, long End)>(tasks.Count);
        foreach (var row in tasks)
        {
            var (start, end) = SpanOf(snapshot.Tasks[row]);
            spans.Add((row, start, end));
        }

        spans.Sort(static (x, y) => x.Start != y.Start ? x.Start.CompareTo(y.Start) : x.Row.CompareTo(y.Row));
        var ends = new List<long>();
        var result = new List<(int Row, int Lane)>(spans.Count);
        foreach (var (row, start, end) in spans)
        {
            var lane = ends.FindIndex(x => x <= start);
            if (lane < 0)
            {
                lane = ends.Count;
                ends.Add(end);
            }
            else
            {
                ends[lane] = end;
            }

            result.Add((row, lane));
        }

        return [.. result];
    }

    private (long Start, long End) SpanOf(GanttTask task)
    {
        if (!options.Hourly)
        {
            return (Dates.StartDay(task).DayNumber, Dates.FinishDay(task).DayNumber + 1L);
        }

        var start = 2 * TimePlace.Minutes(task.Start);
        var finish = 2 * TimePlace.Minutes(task.Finish);
        return finish > start ? (start, finish) : (start - 1, start + 1);
    }
}
