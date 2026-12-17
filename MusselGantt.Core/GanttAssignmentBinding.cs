namespace MusselGantt;

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttAssignmentBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IAssignmentSide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly BoundItems<TItem, (string Task, string Resource)> bound;

    private readonly Dictionary<string, TItem[]> byTask = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttTask, TItem[]> remembered = [];

    private readonly List<(TItem Item, (string Task, string Resource)? Pair)> oldPairs = [];

    private readonly Dictionary<string, TItem[]?> oldItems = new(StringComparer.Ordinal);

    private BoundId<TItem>? task;

    private BoundId<TItem>? resource;

    private BoundSlot<TItem, int>? units;

    internal GanttAssignmentBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
    {
        this.hub = hub;
        bound = new BoundItems<TItem, (string Task, string Resource)>(hub, listName, "assignments", source);
    }

    public Func<TItem>? Create { get; set; }

    IBoundItems IBindingSide.Items => bound;

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, string?>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, int>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, long>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Task(Expression<Func<TItem, Guid>> property) => Set(out task, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, string?>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, int>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, long>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Resource(Expression<Func<TItem, Guid>> property) => Set(out resource, BoundId<TItem>.Of(property));

    public GanttAssignmentBinding<TItem> Units(Expression<Func<TItem, int>> property) => Set(out units, BoundSlot<TItem, int>.Of(property));

    internal void Validate()
    {
        if ((task is null) || (resource is null))
        {
            throw new InvalidOperationException("The assignments need the properties of Task and Resource.");
        }

        BindingItems.RequireConstructor(Create);
        string?[] names = [task.Name, resource.Name, units?.Name];
        bound.Names.UnionWith(names.OfType<string>());
    }

    Dictionary<string, List<GanttAssignment>> IAssignmentSide.Read(GanttSnapshot current)
    {
        var next = bound.Source;
        var read = new List<(TItem Item, (string Task, string Resource) Pair)>();
        var result = new Dictionary<string, List<GanttAssignment>>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in next ?? [])
        {
            var (taskId, resourceId) = ReadPair(item, index);
            if (!result.TryGetValue(taskId, out var resources))
            {
                resources = [];
                result[taskId] = resources;
            }

            resources.Add(new GanttAssignment(resourceId, ReadUnits(item, current.Find(taskId), resourceId)));
            read.Add((item, (taskId, resourceId)));
            index++;
        }

        bound.Load(next, read);
        return result;
    }

    BindingRefusal? IBindingSide.Check(IElementReader before, IElementReader after, ChangeSet changes)
    {
        foreach (var taskId in Affected(changes.Tasks.Added, changes.Tasks.Deleted, changes.Tasks.Updated.Where(static x => (x.Value & GanttChangeParts.Assignments) != 0).Select(static x => x.Key)))
        {
            var old = before.Find(taskId)?.Assignments.Select(static x => x.ResourceId).ToArray() ?? [];
            var now = after.Find(taskId)?.Assignments.Select(static x => x.ResourceId).ToArray() ?? [];
            if (!bound.CanChange && !old.ToHashSet(StringComparer.Ordinal).SetEquals(now))
            {
                return BindingRefusal.ReadOnly("assignments");
            }

            foreach (var resourceId in now.Except(old, StringComparer.Ordinal))
            {
                if (!task!.CanHold(taskId))
                {
                    return BindingRefusal.Id(taskId, task.Name);
                }

                if (!resource!.CanHold(resourceId))
                {
                    return BindingRefusal.Id(resourceId, resource.Name);
                }
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) => !task!.CanHold(taskId) ? BindingRefusal.Id(taskId, task.Name) : null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) => !resource!.CanHold(resourceId) ? BindingRefusal.Id(resourceId, resource.Name) : null;

    void IBindingSide.Rebind(GanttSnapshot snapshot)
    {
        byTask.Clear();
        Settle();
        foreach (var group in bound.Bind().GroupBy(static x => x.Key.Task, static x => x.Item, StringComparer.Ordinal))
        {
            byTask.Add(group.Key, [.. group]);
        }
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var taskId in e.DeletedTasks.Concat(e.UpdatedTasks))
        {
            if ((oldItems.TryGetValue(taskId, out var old) ? old : byTask.GetValueOrDefault(taskId)) is { } items)
            {
                remembered.AddOrUpdate(e.Before.Find(taskId)!, items);
            }
        }

        Settle();
        foreach (var taskId in Affected(e.AddedTasks, e.DeletedTasks, e.UpdatedTasks.Where(x => (e.GetTaskChanges(x) & GanttChangeParts.Assignments) != 0)))
        {
            if (e.After.Find(taskId) is { } current)
            {
                Reconcile(current);
            }
            else if (byTask.Remove(taskId, out var items))
            {
                foreach (var item in items)
                {
                    bound.Remove(item);
                }
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        if (!byTask.Remove(change.OldId, out var items))
        {
            return;
        }

        byTask[change.NewId] = items;
        foreach (var item in items)
        {
            bound.Track(item, (change.NewId, ResourceOf(item)));
            if (String.Equals(task!.Read(item), change.OldId, StringComparison.Ordinal))
            {
                task.Write(item, change.NewId);
            }
        }
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
        foreach (var taskId in after.GetAssignedTasks(change.NewId).Select(static x => x.Id))
        {
            foreach (var item in byTask.GetValueOrDefault(taskId, []).Where(x => String.Equals(ResourceOf(x), change.OldId, StringComparison.Ordinal)))
            {
                bound.Track(item, (taskId, change.NewId));
                if (String.Equals(resource!.Read(item), change.OldId, StringComparison.Ordinal))
                {
                    resource.Write(item, change.NewId);
                }
            }
        }
    }

    void IBindingSide.ApplyRenames()
    {
    }

    void IBindingSide.Apply(SnapshotEditor editor)
    {
        if (bound.Take() is not { } taken)
        {
            return;
        }

        var read = taken.Changed.Select(x => (Item: x, Index: bound.IndexOf(x))).Concat(taken.Arrived).Select(x => (x.Item, x.Index, Pair: ReadPair(x.Item, x.Index))).ToList();
        var arrivals = read.Where(x => !bound.TryGetKey(x.Item, out var old) || !Is(old.Task, x.Pair.Task)).ToLookup(static x => x.Pair.Task, static x => x.Item, StringComparer.Ordinal);
        var affected = new HashSet<string>(taken.Removed.Concat(taken.Moved).Concat(taken.Changed).Select(x => bound.KeyOf(x).Task).Concat(read.Select(static x => x.Pair.Task)), StringComparer.Ordinal);
        foreach (var taskId in affected)
        {
            oldItems.Add(taskId, byTask.GetValueOrDefault(taskId));
        }

        oldPairs.AddRange(taken.Removed.Concat(read.Select(static x => x.Item)).Select(x => (x, bound.TryGetKey(x, out var old) ? old : ((string, string)?)null)));
        foreach (var item in taken.Removed)
        {
            bound.Forget(item);
        }

        foreach (var (item, index, pair) in read)
        {
            bound.Track(item, pair, index);
        }

        foreach (var taskId in affected)
        {
            var items = byTask.GetValueOrDefault(taskId, []).Where(x => bound.TryGetKey(x, out var pair) && Is(pair.Task, taskId)).Concat(arrivals[taskId]).OrderBy(bound.IndexOf).ToArray();
            Set(taskId, items);
            var before = hub.Gantt.Find(taskId);
            if (editor.Find(taskId) is not { } existing)
            {
                if ((items.Length > 0) && (before is null))
                {
                    throw new GanttException($"The task '{taskId}' does not exist.");
                }

                continue;
            }

            GanttAssignment[] desired =
            [
                .. items.Select(ResourceOf).Zip(items)
                    .Where(x => editor.HasResource(x.First) || !IsAssigned(before, x.First))
                    .Select(x => new GanttAssignment(x.First, ReadUnits(x.Second, existing, x.First)))
            ];
            if (!existing.Assignments.AsSpan().SequenceEqual(desired))
            {
                editor.ReplaceTask(existing with { Assignments = [.. desired] });
            }
        }
    }

    void IBindingSide.EndApply(bool applied)
    {
        foreach (var (item, pair) in applied ? [] : oldPairs)
        {
            if (pair is { } old)
            {
                bound.Track(item, old);
            }
            else
            {
                bound.Forget(item);
            }
        }

        foreach (var (taskId, items) in applied ? [] : oldItems)
        {
            Set(taskId, items ?? []);
        }

        Settle();
    }

    void IBindingSide.Detach()
    {
        bound.Detach();
        byTask.Clear();
        Settle();
    }

    private static bool Is(string value, string id) => String.Equals(value, id, StringComparison.Ordinal);

    private static IEnumerable<string> Affected(IEnumerable<string> added, IEnumerable<string> deleted, IEnumerable<string> updated) =>
        added.Concat(deleted).Concat(updated).Distinct(StringComparer.Ordinal);

    private GanttAssignmentBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

    private static bool IsAssigned(GanttTask? task, string resourceId) => (task?.Assignments ?? []).Any(x => Is(x.ResourceId, resourceId));

    private static int UnitsIn(GanttTask task, string resourceId)
    {
        foreach (var assignment in task.Assignments)
        {
            if (Is(assignment.ResourceId, resourceId))
            {
                return assignment.Units;
            }
        }

        return 100;
    }

    private int ReadUnits(TItem item, GanttTask? current, string resourceId) => units?.Read(item) ?? (current is null ? 100 : UnitsIn(current, resourceId));

    private (string Task, string Resource) ReadPair(TItem item, int index) =>
        (task!.Read(item) ?? throw new GanttException($"The assignment at {index} in the list has no task."),
            resource!.Read(item) ?? throw new GanttException($"The assignment at {index} in the list has no resource."));

    private string ResourceOf(TItem item) => bound.KeyOf(item).Resource;

    private void Set(string taskId, TItem[] items)
    {
        if (items.Length > 0)
        {
            byTask[taskId] = items;
        }
        else
        {
            byTask.Remove(taskId);
        }
    }

    private void Settle()
    {
        oldPairs.Clear();
        oldItems.Clear();
    }

    private void Reconcile(GanttTask current)
    {
        var items = byTask.GetValueOrDefault(current.Id, []);
        var desired = current.Assignments.Select(static x => x.ResourceId).ToArray();
        if (items.Select(ResourceOf).SequenceEqual(desired, StringComparer.Ordinal) || !bound.CanChange)
        {
            foreach (var item in items.Where(x => !bound.IsWaiting(x)))
            {
                units?.Write(item, UnitsIn(current, ResourceOf(item)));
            }

            return;
        }

        foreach (var item in items.Where(x => !desired.Contains(ResourceOf(x), StringComparer.Ordinal)).ToArray())
        {
            bound.Remove(item);
        }

        var kept = items.Where(bound.Contains).ToDictionary(ResourceOf, StringComparer.Ordinal);
        Arrange([.. desired.Where(kept.ContainsKey).Select(x => kept[x]).Where(x => bound.IndexOf(x) >= 0)]);
        var reuse = remembered.TryGetValue(current, out var old) ? old : [];
        var result = desired.Select(x =>
            kept.GetValueOrDefault(x)
            ?? Array.Find(reuse, y => !bound.Contains(y) && String.Equals(resource!.Read(y), x, StringComparison.Ordinal))
            ?? BindingItems.New(Create)).ToArray();
        for (var i = 0; i < result.Length; i++)
        {
            var item = result[i];
            if (bound.IsWaiting(item))
            {
                continue;
            }

            var arrives = !bound.Contains(item);
            bound.Track(item, (current.Id, desired[i]));
            task!.Write(item, current.Id);
            resource!.Write(item, desired[i]);
            units?.Write(item, current.Assignments[i].Units);
            if (arrives)
            {
                bound.Insert(PositionFor(result, i), item);
            }
        }

        Set(current.Id, result);
    }

    private void Arrange(TItem[] items)
    {
        var places = items.Select(bound.IndexOf).ToArray();
        if (places.Zip(places.Skip(1), static (x, y) => x < y).All(static x => x))
        {
            return;
        }

        foreach (var item in items)
        {
            bound.RemoveAt(bound.IndexOf(item));
        }

        var first = places.Min();
        for (var i = 0; i < items.Length; i++)
        {
            bound.Insert(first + i, items[i]);
        }
    }

    private int PositionFor(TItem[] result, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (bound.IndexOf(result[i]) is var position and >= 0)
            {
                return position + 1;
            }
        }

        for (var i = index + 1; i < result.Length; i++)
        {
            if (bound.IndexOf(result[i]) is var position and >= 0)
            {
                return position;
            }
        }

        return bound.Count;
    }
}
