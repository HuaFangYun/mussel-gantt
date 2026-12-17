namespace MusselGantt.Internal;

internal sealed class LinkRows
{
    private const int LongSpan = 64;

    private const int EditLimit = 64;

    private readonly GanttLink[] links;

    private readonly GanttLink[] longs;

    private readonly int reach;

    private LinkRows(GanttLink[] links, GanttLink[] longs, int reach)
    {
        this.links = links;
        this.longs = longs;
        this.reach = reach;
    }

    public static LinkRows Empty { get; } = new([], [], LongSpan);

    public int Count => links.Length;

    public static LinkRows Of(RowLayout layout)
    {
        var keys = new List<long>();
        var shown = new List<GanttLink>();
        foreach (var link in layout.Snapshot.Index.Links.Links)
        {
            if (layout.SpanOf(link) is { } span)
            {
                keys.Add(((long)span.Low << 32) | (uint)shown.Count);
                shown.Add(link);
            }
        }

        GanttLink[] links = [.. shown];
        Array.Sort(keys.ToArray(), links);
        return new LinkRows(links, LongsIn(layout, links), LongSpan);
    }

    public ReadOnlySpan<GanttLink> StartingIn(RowLayout layout, int first, int last) => links.AsSpan(LowerBound(layout, links, first)..LowerBound(layout, links, last + 1));

    public List<GanttLink> Crossing(RowLayout layout, int row)
    {
        var found = new List<GanttLink>();
        Add(longs.AsSpan(0, LowerBound(layout, longs, row - reach)));
        Add(links.AsSpan(LowerBound(layout, links, row - reach)..LowerBound(layout, links, row)));
        return found;

        void Add(ReadOnlySpan<GanttLink> candidates)
        {
            foreach (var link in candidates)
            {
                if (layout.SpanOf(link)!.Value.High >= row)
                {
                    found.Add(link);
                }
            }
        }
    }

    public LinkRows After(RowLayout before, RowLayout after, IReadOnlyList<int> differing)
    {
        var old = before.Snapshot.Index.Tasks;
        var tasks = after.Snapshot.Index.Tasks;
        var removed = new HashSet<GanttLink>();
        var added = new HashSet<GanttLink>();
        var limit = reach;
        foreach (var slot in differing)
        {
            var from = old.At(slot);
            var to = tasks.At(slot);
            if (!ReferenceEquals(from?.Incoming, to?.Incoming))
            {
                GanttLink[] was = [.. (from?.Incoming ?? NodeList<GanttLink>.Empty).Items];
                GanttLink[] now = [.. (to?.Incoming ?? NodeList<GanttLink>.Empty).Items];
                removed.UnionWith(was.Except(now));
                added.UnionWith(now.Except(was));
            }

            if (from is null)
            {
                limit++;
            }
            else if (to is not null)
            {
                foreach (var root in from.Parent == to.Parent ? Reordered(slot, old, tasks) : [slot, .. Reordered(slot, old, tasks)])
                {
                    limit += tasks[root].Size;
                    foreach (var member in tasks.Subtree(root))
                    {
                        GanttLink[] touching = [.. tasks[member].Incoming.Items, .. tasks[member].Outgoing.Items];
                        removed.UnionWith(touching);
                        added.UnionWith(touching);
                    }
                }
            }

            if (removed.Count + added.Count > EditLimit)
            {
                return Of(after);
            }
        }

        if ((removed.Count == 0) && (added.Count == 0) && (limit == reach))
        {
            return this;
        }

        var next = Edit(links, before, after, removed, added.Where(x => after.SpanOf(x) is not null));
        return limit > 2 * LongSpan
            ? new LinkRows(next, LongsIn(after, next), LongSpan)
            : new LinkRows(next, Edit(longs, before, after, removed, added.Where(x => (after.SpanOf(x) is { } span) && (span.High - span.Low > LongSpan))), limit);
    }

    private static GanttLink[] LongsIn(RowLayout layout, IEnumerable<GanttLink> links) =>
        [.. links.Where(x => (layout.SpanOf(x) is { } span) && (span.High - span.Low > LongSpan))];

    private static int[] Reordered(int slot, TaskTable old, TaskTable tasks)
    {
        if (ReferenceEquals(old[slot].Children, tasks[slot].Children))
        {
            return [];
        }

        var before = old[slot].Children.Items;
        var after = tasks[slot].Children.Items;
        var start = before.CommonPrefixLength(after);
        var end = 0;
        while ((end < Math.Min(before.Length, after.Length) - start) && (before[^(end + 1)] == after[^(end + 1)]))
        {
            end++;
        }

        int[] kept = [.. before[start..^end].ToArray().Where(x => tasks.At(x)?.Parent == slot)];
        int[] now = [.. after[start..^end].ToArray().Where(x => old.At(x)?.Parent == slot)];
        return kept.AsSpan().SequenceEqual(now) ? [] : now;
    }

    private static GanttLink[] Edit(IEnumerable<GanttLink> source, RowLayout before, RowLayout after, IEnumerable<GanttLink> removed, IEnumerable<GanttLink> added)
    {
        var list = new List<GanttLink>(source);
        foreach (var link in removed)
        {
            if ((before.SpanOf(link) is { } span) && (IndexIn(before, list, span.Low, link.Order) is var index) && (index < list.Count) && ReferenceEquals(list[index], link))
            {
                list.RemoveAt(index);
            }
        }

        foreach (var link in added)
        {
            list.Insert(IndexIn(after, list, after.SpanOf(link)!.Value.Low, link.Order), link);
        }

        return [.. list];
    }

    private static int LowerBound(RowLayout layout, IReadOnlyList<GanttLink> list, int low) => IndexIn(layout, list, low, Int64.MinValue);

    private static int IndexIn(RowLayout layout, IReadOnlyList<GanttLink> list, int low, long order)
    {
        var first = 0;
        var last = list.Count;
        while (first < last)
        {
            var middle = (first + last) / 2;
            var current = layout.SpanOf(list[middle])!.Value.Low;
            if ((current < low) || ((current == low) && (list[middle].Order < order)))
            {
                first = middle + 1;
            }
            else
            {
                last = middle;
            }
        }

        return first;
    }
}
