namespace MusselGantt.Internal;

internal sealed class RowLayout
{
    public const int TotalRow = -1;

    public const int EmptyRow = -2;

    public const int ResourceRow = -3;

    public const int UnassignedRow = -4;

    private readonly int[] rows;

    private readonly int[] anchors;

    private readonly int[]? kept;

    private readonly int[]? resources;

    private readonly int[]? levels;

    private readonly bool[]? parents;

    private readonly int[]? tops;

    private readonly Dictionary<int, (int Row, int Lane)[]>? lanes;

    private readonly HashSet<int>? stacked;

    private const int LongSpan = 64;

    private (int Low, int High, GanttDependency Dependency)[]? spans;

    private int[] longSpans = [];

    public RowLayout(GanttSnapshot snapshot, IReadOnlyCollection<string> collapsed, bool total, bool empty, IReadOnlySet<string>? filtered = null)
    {
        Snapshot = snapshot;
        var tasks = snapshot.Tasks;
        anchors = new int[tasks.Length];
        if (filtered is not null)
        {
            kept = new int[tasks.Length + 1];
            for (var i = 0; i < tasks.Length; i++)
            {
                kept[i + 1] = kept[i] + (filtered.Contains(tasks[i].Id) ? 0 : 1);
            }
        }

        var list = new List<int>(tasks.Length + 2);
        if (total)
        {
            list.Add(TotalRow);
        }

        var hidden = 0;
        var hiddenEnd = 0;
        var hiddenAnchor = 0;
        for (var i = 0; i < tasks.Length; i++)
        {
            var size = snapshot.SizeAt(i);
            if ((kept is not null) && (kept[i + size] == kept[i]))
            {
                anchors[i] = -1;
                hidden++;
                continue;
            }

            if (i < hiddenEnd)
            {
                anchors[i] = hiddenAnchor;
                continue;
            }

            anchors[i] = list.Count;
            list.Add(i);
            if ((size > 1) && collapsed.Contains(tasks[i].Id))
            {
                hiddenEnd = i + size;
                hiddenAnchor = anchors[i];
            }
        }

        if (empty)
        {
            list.Add(EmptyRow);
        }

        rows = [.. list];
        FilteredCount = hidden;
    }

    private RowLayout(GanttSnapshot snapshot, ResourceRows built)
    {
        Snapshot = snapshot;
        rows = [.. built.Rows];
        anchors = built.Anchors;
        resources = [.. built.Resources];
        levels = [.. built.Levels];
        parents = [.. built.Parents];
        lanes = built.Lanes;
        stacked = built.Stacked.Count > 0 ? built.Stacked : null;
        FilteredCount = built.Hidden;
        if (built.Units.Exists(static x => x > 1))
        {
            tops = new int[rows.Length + 1];
            for (var i = 0; i < rows.Length; i++)
            {
                tops[i + 1] = tops[i] + built.Units[i];
            }
        }
    }

    public GanttSnapshot Snapshot { get; }

    public int Count => rows.Length;

    public int FilteredCount { get; }

    public bool ByResource => resources is not null;

    public int TotalUnits => tops?[^1] ?? rows.Length;

    public bool Uniform => tops is null;

    public int this[int index] => rows[index];

    public static RowLayout ForResources(GanttSnapshot snapshot, IReadOnlyCollection<string> collapsed, bool total, IReadOnlySet<string>? filtered = null, bool hourly = false)
    {
        var built = new ResourceRows(snapshot, collapsed, filtered, hourly);
        if (total)
        {
            built.Add(TotalRow, -1, 0, false, 1);
        }

        foreach (var resource in snapshot.Resources)
        {
            if ((resource.ParentId is null) || (snapshot.FindResource(resource.ParentId) is null))
            {
                built.AddResource(resource);
            }
        }

        built.AddUnassigned();
        built.AnchorHidden();
        return new RowLayout(snapshot, built);
    }

    public int ResourceAt(int index) => resources?[index] ?? -1;

    public bool SameRows(RowLayout other)
    {
        if ((Count != other.Count) || (ByResource != other.ByResource))
        {
            return false;
        }

        for (var i = 0; i < Count; i++)
        {
            var row = this[i];
            var otherRow = other[i];
            var resource = ResourceAt(i);
            var otherResource = other.ResourceAt(i);
            if ((row >= 0 ? (otherRow < 0) || !String.Equals(Snapshot.Tasks[row].Id, other.Snapshot.Tasks[otherRow].Id, StringComparison.Ordinal) : row != otherRow) ||
                (resource >= 0 ? (otherResource < 0) || !String.Equals(Snapshot.Resources[resource].Id, other.Snapshot.Resources[otherResource].Id, StringComparison.Ordinal) : resource != otherResource))
            {
                return false;
            }
        }

        return true;
    }

    public int LevelAt(int index) => levels?[index] ?? 0;

    public bool IsParentAt(int index) => (parents is not null) && parents[index];

    public int Top(int index) => tops?[index] ?? index;

    public int UnitsAt(int index) => tops is null ? 1 : tops[index + 1] - tops[index];

    public int IndexAtUnit(int unit)
    {
        if (tops is null)
        {
            return Math.Max(0, unit);
        }

        var lo = 0;
        var hi = rows.Length - 1;
        while (lo < hi)
        {
            var middle = (lo + hi + 1) / 2;
            if (tops[middle] <= unit)
            {
                lo = middle;
            }
            else
            {
                hi = middle - 1;
            }
        }

        return Math.Max(0, lo);
    }

    public IReadOnlyList<(int Row, int Lane)> LanesAt(int index) => (lanes is not null) && lanes.TryGetValue(index, out var found) ? found : [];

    public IEnumerable<(int Index, int Units)> TallRows()
    {
        if (tops is null)
        {
            yield break;
        }

        for (var i = 0; i < rows.Length; i++)
        {
            if (tops[i + 1] - tops[i] > 1)
            {
                yield return (i, tops[i + 1] - tops[i]);
            }
        }
    }

    public int AnchorOf(int taskRow) => anchors[taskRow];

    public int AnchorOf(string id) => Snapshot.RowOf(id) is >= 0 and var row ? anchors[row] : -1;

    public bool IsShown(int taskRow) => (anchors[taskRow] >= 0) && (rows[anchors[taskRow]] == taskRow);

    public bool IsFiltered(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && (anchors[row] < 0);

    public bool IsVisible(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && (IsShown(row) || ((stacked is not null) && stacked.Contains(row)));

    public bool CanToggle(int taskRow)
    {
        if (ByResource)
        {
            return false;
        }

        var size = Snapshot.SizeAt(taskRow);
        return kept is null ? size > 1 : kept[taskRow + size] - kept[taskRow + 1] > 0;
    }

    public int IndexOf(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && IsShown(row) ? anchors[row] : -1;

    public int SpanCount => Spans().Length;

    public GanttDependency SpanAt(int index) => Spans()[index].Dependency;

    public IEnumerable<GanttDependency> DependenciesIn(int first, int last)
    {
        var all = Spans();
        foreach (var index in SpansIn(first, last))
        {
            yield return all[index].Dependency;
        }
    }

    public List<int> SpansIn(int first, int last)
    {
        var all = Spans();
        var found = new List<int>();
        foreach (var index in longSpans)
        {
            if ((all[index].Low <= last) && (all[index].High >= first))
            {
                found.Add(index);
            }
        }

        for (var i = LowerBound(all, first - LongSpan); i < all.Length; i++)
        {
            var (spanLow, spanHigh, _) = all[i];
            if (spanLow > last)
            {
                break;
            }

            if ((spanHigh >= first) && (spanHigh - spanLow <= LongSpan))
            {
                found.Add(i);
            }
        }

        return found;
    }

    public (int Start, int End) SpansStartingIn(int first, int last)
    {
        var all = Spans();
        return (LowerBound(all, first), LowerBound(all, last + 1));
    }

    public List<int> SpansCrossing(int row)
    {
        var all = Spans();
        var found = new List<int>();
        foreach (var index in longSpans)
        {
            if ((all[index].Low < row) && (all[index].High >= row))
            {
                found.Add(index);
            }
        }

        for (var i = LowerBound(all, row - LongSpan); (i < all.Length) && (all[i].Low < row); i++)
        {
            if ((all[i].High >= row) && (all[i].High - all[i].Low <= LongSpan))
            {
                found.Add(i);
            }
        }

        return found;
    }

    private static int LowerBound((int Low, int High, GanttDependency Dependency)[] all, int low)
    {
        var lo = 0;
        var hi = all.Length;
        while (lo < hi)
        {
            var middle = (lo + hi) / 2;
            if (all[middle].Low < low)
            {
                lo = middle + 1;
            }
            else
            {
                hi = middle;
            }
        }

        return lo;
    }

    private (int Low, int High, GanttDependency Dependency)[] Spans()
    {
        if (spans is { } built)
        {
            return built;
        }

        if (ByResource)
        {
            spans = [];
            return spans;
        }

        var list = new List<(int Low, int High, GanttDependency Dependency)>(Snapshot.Dependencies.Length);
        foreach (var dependency in Snapshot.Dependencies)
        {
            var from = Snapshot.RowOf(dependency.PredecessorId);
            var to = Snapshot.RowOf(dependency.SuccessorId);
            if ((from < 0) || (to < 0))
            {
                continue;
            }

            var a = anchors[from];
            var b = anchors[to];
            if ((a >= 0) && (b >= 0) && (a != b))
            {
                list.Add((Math.Min(a, b), Math.Max(a, b), dependency));
            }
        }

        list.Sort(static (x, y) => x.Low.CompareTo(y.Low));
        var longs = new List<int>();
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].High - list[i].Low > LongSpan)
            {
                longs.Add(i);
            }
        }

        longSpans = [.. longs];
        spans = [.. list];
        return spans;
    }

    private sealed class ResourceRows
    {
        private readonly GanttSnapshot snapshot;

        private readonly IReadOnlyCollection<string> collapsed;

        private readonly IReadOnlySet<string>? filtered;

        private readonly bool hourly;

        private readonly Dictionary<string, int> indexes;

        private readonly HashSet<int> hiddenRows = [];

        private readonly Dictionary<int, int> hiddenAnchors = [];

        private readonly Dictionary<int, int> stackedAnchors = [];

        public ResourceRows(GanttSnapshot snapshot, IReadOnlyCollection<string> collapsed, IReadOnlySet<string>? filtered, bool hourly)
        {
            this.snapshot = snapshot;
            this.collapsed = collapsed;
            this.filtered = filtered;
            this.hourly = hourly;
            Anchors = new int[snapshot.Tasks.Length];
            Array.Fill(Anchors, -1);
            indexes = new Dictionary<string, int>(snapshot.Resources.Length, StringComparer.Ordinal);
            for (var i = 0; i < snapshot.Resources.Length; i++)
            {
                indexes[snapshot.Resources[i].Id] = i;
            }
        }

        public List<int> Rows { get; } = [];

        public List<int> Resources { get; } = [];

        public List<int> Levels { get; } = [];

        public List<bool> Parents { get; } = [];

        public List<int> Units { get; } = [];

        public Dictionary<int, (int Row, int Lane)[]> Lanes { get; } = [];

        public int[] Anchors { get; }

        public HashSet<int> Stacked { get; } = [];

        public int Hidden => hiddenRows.Count;

        public void Add(int row, int resource, int level, bool parent, int units)
        {
            Rows.Add(row);
            Resources.Add(resource);
            Levels.Add(level);
            Parents.Add(parent);
            Units.Add(units);
        }

        public void AddResource(GanttResource root)
        {
            var stack = new Stack<(GanttResource Resource, int Level)>();
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                var (resource, level) = stack.Pop();
                var resourceIndex = indexes[resource.Id];
                var tasks = Shown(snapshot.AssignedRowsOf(resource.Id).Select(static x => x.Row));
                var children = snapshot.ChildResourcesOf(resource.Id);
                var parent = (tasks.Count > 0) || (children.Count > 0);
                var index = Rows.Count;
                if (!parent || !collapsed.Contains(resource.Id))
                {
                    Add(ResourceRow, resourceIndex, level, parent, 1);
                    AddTasks(tasks, resourceIndex, level + 1);
                    for (var i = children.Count - 1; i >= 0; i--)
                    {
                        stack.Push((children[i], level + 1));
                    }

                    continue;
                }

                var units = 1;
                if (children.Count == 0)
                {
                    var stacked = Stack(tasks);
                    Lanes[index] = stacked;
                    foreach (var (row, _) in stacked)
                    {
                        stackedAnchors.TryAdd(row, index);
                        Stacked.Add(row);
                    }

                    units = Math.Max(1, stacked.Length == 0 ? 1 : stacked.Max(static x => x.Lane) + 1);
                }

                Add(ResourceRow, resourceIndex, level, true, units);
                Hide(resource, index);
            }
        }

        public void AnchorHidden()
        {
            foreach (var (row, index) in stackedAnchors)
            {
                if (Anchors[row] < 0)
                {
                    Anchors[row] = index;
                }
            }

            foreach (var (row, index) in hiddenAnchors)
            {
                if (Anchors[row] < 0)
                {
                    Anchors[row] = index;
                }
            }
        }

        public void AddUnassigned()
        {
            Add(UnassignedRow, -1, 0, false, 1);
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
                if (Anchors[row] < 0)
                {
                    Anchors[row] = Rows.Count;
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

                var children = snapshot.ChildResourcesOf(current.Id);
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    stack.Push(children[i]);
                }
            }
        }

        private List<int> Shown(IEnumerable<int> rows)
        {
            var shown = new List<int>();
            foreach (var row in rows)
            {
                if ((filtered is not null) && filtered.Contains(snapshot.Tasks[row].Id))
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
            if (!hourly)
            {
                return (Dates.StartDay(task).DayNumber, Dates.FinishDay(task).DayNumber + 1L);
            }

            var start = 2 * TimePlace.Minutes(task.Start);
            var finish = 2 * TimePlace.Minutes(task.Finish);
            return finish > start ? (start, finish) : (start - 1, start + 1);
        }
    }
}
