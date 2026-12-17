namespace MusselGantt.Internal;

internal interface IRowOrder
{
    int Count { get; }

    int FilteredCount { get; }

    int this[int index] { get; }

    int AnchorOf(int taskRow);
}

internal sealed class TaskRows : IRowOrder
{
    private readonly RowTable rows;

    private readonly Gap[] gaps;

    private readonly int shown;

    private readonly int offset;

    private readonly bool empty;

    public TaskRows(GanttSnapshot snapshot, RowOptions options)
    {
        rows = snapshot.Index.Rows;
        offset = options.Total ? 1 : 0;
        empty = options.Empty;
        gaps = Gaps(CollapsedIn(snapshot, options.Collapsed), options.Filtered is { } filtered ? FilteredIn(snapshot, filtered) : [], offset);
        shown = snapshot.Tasks.Length - HiddenBefore(gaps.Length);
        FilteredCount = gaps.Where(static x => x.Anchor < 0).Sum(static x => x.End - x.Row);
    }

    public int Count => offset + shown + (empty ? 1 : 0);

    public int FilteredCount { get; }

    public int this[int index]
    {
        get
        {
            var position = index - offset;
            return position < 0 ? RowLayout.TotalRow : position < shown ? position + HiddenBefore(GapsAbove(position)) : RowLayout.EmptyRow;
        }
    }

    public int AnchorOf(int taskRow)
    {
        var count = GapsUpTo(taskRow);
        return (count > 0) && (taskRow < gaps[count - 1].End) ? gaps[count - 1].Anchor : taskRow - HiddenBefore(count) + offset;
    }

    public bool HasUnfiltered(int first, int end) => (GapsUpTo(first) is var count) && ((count == 0) || (gaps[count - 1].Anchor >= 0) || (gaps[count - 1].End < end));

    public bool Same(TaskRows other)
    {
        if ((shown != other.shown) || (offset != other.offset) || (empty != other.empty))
        {
            return false;
        }

        for (var position = 0; position < shown;)
        {
            var slots = RunAt(position);
            var others = other.RunAt(position);
            var length = Math.Min(slots.Length, others.Length);
            if (!slots[..length].SequenceEqual(others[..length]))
            {
                return false;
            }

            position += length;
        }

        return true;
    }

    private static List<(int Row, int End)> CollapsedIn(GanttSnapshot snapshot, IEnumerable<string> collapsed)
    {
        var result = new List<(int Row, int End)>();
        foreach (var id in collapsed)
        {
            if ((snapshot.RowOf(id) is >= 0 and var row) && (snapshot.SizeAt(row) is > 1 and var size))
            {
                result.Add((row + 1, row + size));
            }
        }

        result.Sort();
        return result;
    }

    private static List<(int Row, int End)> FilteredIn(GanttSnapshot snapshot, IReadOnlySet<string> filtered)
    {
        var tasks = snapshot.Tasks;
        var kept = new int[tasks.Length + 1];
        for (var row = 0; row < tasks.Length; row++)
        {
            kept[row + 1] = kept[row] + (filtered.Contains(tasks[row].Id) ? 0 : 1);
        }

        var result = new List<(int Row, int End)>();
        for (var row = 0; row < tasks.Length;)
        {
            var end = row + snapshot.SizeAt(row);
            if (kept[end] > kept[row])
            {
                row++;
                continue;
            }

            if ((result.Count > 0) && (result[^1].End == row))
            {
                result[^1] = (result[^1].Row, end);
            }
            else
            {
                result.Add((row, end));
            }

            row = end;
        }

        return result;
    }

    private static Gap[] Gaps(List<(int Row, int End)> collapsed, List<(int Row, int End)> filtered, int offset)
    {
        var result = new List<Gap>(collapsed.Count + filtered.Count);
        var next = 0;
        foreach (var (first, end) in collapsed)
        {
            Filter(first);
            var start = result.Count > 0 ? result[^1].End : 0;
            if (start >= first)
            {
                continue;
            }

            var anchor = first - 1 - (result.Count > 0 ? result[^1].Hidden : 0) + offset;
            for (var row = first; row < end; row = result[^1].End)
            {
                if ((next < filtered.Count) && (filtered[next].Row == row))
                {
                    Add(filtered[next].Row, filtered[next].End, -1);
                    next++;
                }
                else
                {
                    Add(row, next < filtered.Count ? Math.Min(end, filtered[next].Row) : end, anchor);
                }
            }
        }

        Filter(Int32.MaxValue);
        return [.. result];

        void Filter(int limit)
        {
            for (; (next < filtered.Count) && (filtered[next].Row < limit); next++)
            {
                Add(filtered[next].Row, filtered[next].End, -1);
            }
        }

        void Add(int row, int end, int anchor) => result.Add(new Gap(row, end, anchor, (result.Count > 0 ? result[^1].Hidden : 0) + end - row));
    }

    private ReadOnlySpan<int> RunAt(int position)
    {
        var count = GapsAbove(position);
        var row = position + HiddenBefore(count);
        return rows.Slots[row..(count < gaps.Length ? gaps[count].Row : rows.Slots.Length)];
    }

    private int HiddenBefore(int count) => count == 0 ? 0 : gaps[count - 1].Hidden;

    private int GapsUpTo(int row)
    {
        var low = 0;
        var high = gaps.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (gaps[middle].Row <= row)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private int GapsAbove(int position)
    {
        var low = 0;
        var high = gaps.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (gaps[middle].Row - HiddenBefore(middle) <= position)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private readonly record struct Gap(int Row, int End, int Anchor, int Hidden);
}
