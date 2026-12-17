namespace MusselGantt.Internal;

internal readonly record struct RowOptions(IReadOnlyCollection<string> Collapsed)
{
    public IReadOnlySet<string>? Filtered { get; init; }

    public bool Total { get; init; }

    public bool Empty { get; init; }

    public bool ByResource { get; init; }

    public bool Hourly { get; init; }
}

internal sealed class RowLayout
{
    public const int TotalRow = -1;

    public const int EmptyRow = -2;

    public const int ResourceRow = -3;

    public const int UnassignedRow = -4;

    private readonly IRowOrder rows;

    private readonly ResourceRows? resources;

    private LinkRows? links;

    public RowLayout(GanttSnapshot snapshot, RowOptions options)
        : this(snapshot, options, options.ByResource ? new ResourceRows(snapshot, options) : new TaskRows(snapshot, options))
    {
    }

    private RowLayout(GanttSnapshot snapshot, RowOptions options, IRowOrder rows)
    {
        Snapshot = snapshot;
        Options = options;
        this.rows = rows;
        resources = rows as ResourceRows;
        links = options.ByResource ? LinkRows.Empty : null;
    }

    public GanttSnapshot Snapshot { get; }

    public RowOptions Options { get; }

    public int Count => rows.Count;

    public int FilteredCount => rows.FilteredCount;

    public bool ByResource => Options.ByResource;

    public int TotalUnits => resources?.TotalUnits ?? rows.Count;

    public bool Uniform => resources?.Uniform ?? true;

    public int LinkCount => Links.Count;

    private LinkRows Links => links ??= LinkRows.Of(this);

    public int this[int index] => rows[index];

    public bool IsFor(GanttSnapshot snapshot, RowOptions value) => ReferenceEquals(Snapshot, snapshot) && (Options == value);

    public RowLayout After(GanttSnapshot next, RowOptions value, IReadOnlyList<int>? differing)
    {
        if ((Options != value) || (differing is null) || !(resources?.IsFor(next, differing) ?? true))
        {
            return new RowLayout(next, value);
        }

        var sameRows = ReferenceEquals(next.Index.Rows, Snapshot.Index.Rows);
        var layout = new RowLayout(next, value, sameRows ? rows : new TaskRows(next, value));
        layout.links ??= sameRows || (value.Filtered is null) ? links?.After(this, layout, differing) : null;
        return layout;
    }

    public bool SameRows(RowLayout other)
    {
        if (ReferenceEquals(rows, other.rows))
        {
            return true;
        }

        if ((Count != other.Count) || (ByResource != other.ByResource))
        {
            return false;
        }

        if ((rows is TaskRows order) && (other.rows is TaskRows otherOrder) && ReferenceEquals(Snapshot.Index.Tasks.Numbers, other.Snapshot.Index.Tasks.Numbers))
        {
            return order.Same(otherOrder);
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

    public int ResourceAt(int index) => resources?.ResourceAt(index) ?? -1;

    public int LevelAt(int index) => resources?.LevelAt(index) ?? 0;

    public bool IsParentAt(int index) => resources?.IsParentAt(index) ?? false;

    public int Top(int index) => resources?.Top(index) ?? index;

    public int UnitsAt(int index) => resources?.UnitsAt(index) ?? 1;

    public int IndexAtUnit(int unit) => Uniform ? Math.Max(0, unit) : resources!.IndexAtUnit(unit);

    public IReadOnlyList<(int Row, int Lane)> LanesAt(int index) => resources?.LanesAt(index) ?? [];

    public IEnumerable<(int Index, int Units)> TallRows()
    {
        for (var i = 0; !Uniform && (i < Count); i++)
        {
            if (UnitsAt(i) is > 1 and var units)
            {
                yield return (i, units);
            }
        }
    }

    public int AnchorOf(int taskRow) => rows.AnchorOf(taskRow);

    public int AnchorOf(string id) => Snapshot.RowOf(id) is >= 0 and var row ? rows.AnchorOf(row) : -1;

    public bool IsFiltered(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && (rows.AnchorOf(row) < 0);

    public bool IsVisible(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && (IsShown(row) || (resources?.IsStacked(row) ?? false));

    public bool CanToggle(int taskRow) => (rows is TaskRows order) && (Snapshot.SizeAt(taskRow) is > 1 and var size) && order.HasUnfiltered(taskRow + 1, taskRow + size);

    public int IndexOf(string id) => (Snapshot.RowOf(id) is >= 0 and var row) && IsShown(row) ? rows.AnchorOf(row) : -1;

    public (int Low, int High)? SpanOf(GanttLink link)
    {
        var from = AnchorAt(link.From);
        var to = AnchorAt(link.To);
        return (from < 0) || (to < 0) || (from == to) ? null : from < to ? (from, to) : (to, from);
    }

    public ReadOnlySpan<GanttLink> LinksStartingIn(int first, int last) => Links.StartingIn(this, first, last);

    public List<GanttLink> LinksCrossing(int row) => Links.Crossing(this, row);

    private int AnchorAt(int slot) => Snapshot.RowOf(slot) is >= 0 and var row ? rows.AnchorOf(row) : -1;

    private bool IsShown(int taskRow) => (rows.AnchorOf(taskRow) is >= 0 and var index) && (rows[index] == taskRow);
}
