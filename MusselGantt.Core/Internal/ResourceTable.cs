namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal sealed class ResourceTable
{
    private readonly List<GanttResource> list;

    private readonly Dictionary<string, GanttResource> byId;

    private Dictionary<string, int>? positions;

    private Dictionary<string, ImmutableArray<GanttResource>>? children;

    public ResourceTable(ImmutableArray<GanttResource> items)
    {
        Items = items;
        list = [.. items];
        byId = new Dictionary<string, GanttResource>(items.Length, StringComparer.Ordinal);
        foreach (var resource in items)
        {
            byId[resource.Id] = resource;
        }
    }

    public ImmutableArray<GanttResource> Items
    {
        get
        {
            if (field.IsDefault)
            {
                field = [.. list];
            }

            return field;
        }
        private set;
    }

    public IReadOnlyDictionary<string, GanttResource> ById => byId;

    public int Count => list.Count;

    public GanttResource? Find(string id) => byId.GetValueOrDefault(id);

    public bool Contains(string id) => byId.ContainsKey(id);

    public ImmutableArray<GanttResource> ChildrenOf(string id)
    {
        children ??= list
            .Where(static x => x.ParentId is not null)
            .GroupBy(static x => x.ParentId!, StringComparer.Ordinal)
            .ToDictionary(static x => x.Key, static x => x.ToImmutableArray(), StringComparer.Ordinal);
        return children.TryGetValue(id, out var found) ? found : [];
    }

    public int PositionOf(string id)
    {
        if (positions is null)
        {
            positions = new Dictionary<string, int>(list.Count, StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                positions[list[i].Id] = i;
            }
        }

        return positions.GetValueOrDefault(id, -1);
    }

    public void Insert(int position, GanttResource resource)
    {
        if (position == list.Count)
        {
            positions?.Add(resource.Id, position);
        }
        else
        {
            positions = null;
        }

        list.Insert(position, resource);
        byId[resource.Id] = resource;
        Forget();
    }

    public void Move(string id, string? beforeId)
    {
        list.RemoveAt(PositionOf(id));
        positions = null;
        Insert(beforeId is null ? list.Count : PositionOf(beforeId), byId[id]);
    }

    public void Replace(GanttResource resource)
    {
        list[PositionOf(resource.Id)] = resource;
        byId[resource.Id] = resource;
        Forget();
    }

    public void Remove(IReadOnlySet<string> ids)
    {
        list.RemoveAll(x => ids.Contains(x.Id));
        foreach (var id in ids)
        {
            byId.Remove(id);
        }

        positions = null;
        Forget();
    }

    private void Forget()
    {
        Items = default;
        children = null;
    }
}
