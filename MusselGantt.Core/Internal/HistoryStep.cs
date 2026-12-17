namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal sealed record Change<T>(T? Before, T? After, bool Moved)
    where T : class;

internal sealed record TaskState(GanttTask Task, int Level, NodeList<int> Siblings, int Position);

internal sealed record LinkState(GanttDependency Dependency, long Order);

internal sealed record HistorySide(TaskNumbers Numbers, ImmutableArray<GanttResource> Resources, CalendarIndex Calendars, DateTime? StatusDate)
{
    public static HistorySide Of(GanttSnapshot snapshot) =>
        new(snapshot.Index.Tasks.Numbers, snapshot.Resources, snapshot.CalendarIndex, snapshot.StatusDate);
}

internal sealed record HistoryStep(
    HistorySide Before,
    HistorySide After,
    ImmutableArray<Change<TaskState>> Tasks,
    ImmutableArray<Change<LinkState>> Links,
    ImmutableArray<Change<GanttResource>> Resources,
    ImmutableArray<string> Targets)
{
    public int Stamp { get; set; }

    public static HistoryStep? Of(GanttSnapshot before, GanttSnapshot after, IEnumerable<string> targets, params ChangeSet[] changes)
    {
        var tasks = TasksOf(before.Index, after.Index, KeysOf(changes.Select(static x => x.Tasks)));
        var links = LinksOf(before.Index.Tasks, after.Index.Tasks, KeysOf(changes.Select(static x => x.Dependencies)).Keys);
        var resources = ResourcesOf(before, after, KeysOf(changes.Select(static x => x.Resources)));
        return tasks.IsEmpty && links.IsEmpty && resources.IsEmpty && SnapshotContent.SameCalendars(before, after) && (before.StatusDate == after.StatusDate)
            ? null
            : new HistoryStep(HistorySide.Of(before), HistorySide.Of(after), tasks, links, resources, [.. targets.Distinct(StringComparer.Ordinal)]);
    }

    private static Dictionary<TKey, bool> KeysOf<TKey>(IEnumerable<ElementChanges<TKey>> changes)
        where TKey : notnull
    {
        var keys = new Dictionary<TKey, bool>();
        foreach (var elements in changes)
        {
            foreach (var key in elements.Added.Concat(elements.Deleted))
            {
                keys[key] = true;
            }

            foreach (var (key, parts) in elements.Updated)
            {
                keys[key] = keys.GetValueOrDefault(key) || ((parts & (GanttChangeParts.Parent | GanttChangeParts.Order)) != GanttChangeParts.None);
            }
        }

        return keys;
    }

    private static ImmutableArray<Change<TaskState>> TasksOf(SnapshotIndex before, SnapshotIndex after, Dictionary<string, bool> ids)
    {
        var result = ImmutableArray.CreateBuilder<Change<TaskState>>();
        foreach (var (id, marked) in ids)
        {
            var from = before.Tasks.SlotOf(id);
            var to = after.Tasks.SlotOf(id);
            var moved = marked && ((from < 0) || (to < 0) || !IsSamePlace(before.Tasks, after.Tasks, from));
            if ((from < 0) ? (to >= 0) : (to < 0) || moved || !SnapshotContent.Same(before.Tasks[from].Task, after.Tasks[to].Task))
            {
                result.Add(new Change<TaskState>(StateOf(before, from, moved), StateOf(after, to, moved), moved));
            }
        }

        return result.DrainToImmutable();
    }

    private static ImmutableArray<Change<LinkState>> LinksOf(TaskTable before, TaskTable after, IEnumerable<GanttDependencyKey> keys)
    {
        var result = ImmutableArray.CreateBuilder<Change<LinkState>>();
        foreach (var key in keys)
        {
            var from = before.LinkOf(key) is { } was ? new LinkState(was.Dependency, was.Order) : null;
            var to = after.LinkOf(key) is { } now ? new LinkState(now.Dependency, now.Order) : null;
            var moved = (from is not null) && (to is not null) && (from.Order != to.Order);
            if ((from is null) ? (to is not null) : (to is null) || moved || !SnapshotContent.Same(from.Dependency, to.Dependency))
            {
                result.Add(new Change<LinkState>(from, to, moved));
            }
        }

        return result.DrainToImmutable();
    }

    private static ImmutableArray<Change<GanttResource>> ResourcesOf(GanttSnapshot before, GanttSnapshot after, Dictionary<string, bool> ids)
    {
        var result = ImmutableArray.CreateBuilder<Change<GanttResource>>();
        var reordered = ids.ContainsValue(true) && !before.Resources.Select(static x => x.Id).SequenceEqual(after.Resources.Select(static x => x.Id), StringComparer.Ordinal);
        foreach (var (id, marked) in ids)
        {
            var from = before.FindResource(id);
            var to = after.FindResource(id);
            var moved = marked && reordered;
            if ((from is null) ? (to is not null) : (to is null) || moved || !SnapshotContent.Same(from, to))
            {
                result.Add(new Change<GanttResource>(from, to, moved));
            }
        }

        return result.DrainToImmutable();
    }

    private static TaskState? StateOf(SnapshotIndex index, int slot, bool placed)
    {
        if (slot < 0)
        {
            return null;
        }

        var node = index.Tasks[slot];
        return placed
            ? new TaskState(node.Task, node.Level, index.Tasks[node.Parent].Children, index.PositionOf(slot))
            : new TaskState(node.Task, node.Level, NodeList<int>.Empty, 0);
    }

    private static bool IsSamePlace(TaskTable before, TaskTable after, int slot)
    {
        if (!ReferenceEquals(before.Numbers, after.Numbers) || (before[slot].Parent != after[slot].Parent))
        {
            return false;
        }

        var parent = before[slot].Parent;
        return before[parent].Children.Items.SequenceEqual(after[parent].Children.Items);
    }
}
