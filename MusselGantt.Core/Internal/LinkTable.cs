namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Runtime.InteropServices;

internal sealed class LinkTable(ImmutableArray<GanttLink> links, ImmutableArray<GanttDependency> items, long next)
{
    public ImmutableArray<GanttLink> Links { get; } = links;

    public ImmutableArray<GanttDependency> Items { get; } = items;

    public long Next { get; } = next;

    public LinkTable With(IEnumerable<(long Order, GanttLink? Link)> edits, long nextOrder)
    {
        var final = new SortedDictionary<long, GanttLink?>();
        foreach (var (order, link) in edits)
        {
            final[order] = link;
        }

        var found = new List<(int Index, bool Replaced, GanttLink? Link)>(final.Count);
        var count = Links.Length;
        foreach (var (order, link) in final)
        {
            var index = IndexOf(order);
            var replaced = (index < Links.Length) && (Links[index].Order == order);
            if (replaced ? !ReferenceEquals(Links[index], link) : link is not null)
            {
                found.Add((index, replaced, link));
                count += (link is null ? 0 : 1) - (replaced ? 1 : 0);
            }
        }

        if (found.Count == 0)
        {
            return new LinkTable(Links, Items, nextOrder);
        }

        var links = new GanttLink[count];
        var items = new GanttDependency[count];
        var source = 0;
        var target = 0;
        foreach (var (index, replaced, link) in found)
        {
            Copy(index);
            if (link is not null)
            {
                links[target] = link;
                items[target++] = link.Dependency;
            }

            source += replaced ? 1 : 0;
        }

        Copy(Links.Length);
        return new LinkTable(ImmutableCollectionsMarshal.AsImmutableArray(links), ImmutableCollectionsMarshal.AsImmutableArray(items), nextOrder);

        void Copy(int end)
        {
            Links.AsSpan(source..end).CopyTo(links.AsSpan(target));
            Items.AsSpan(source..end).CopyTo(items.AsSpan(target));
            target += end - source;
            source = end;
        }
    }

    private int IndexOf(long order)
    {
        var low = 0;
        var high = Links.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (Links[middle].Order < order)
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
}
