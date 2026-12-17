namespace MusselGantt;

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttDependencyBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IDependencySide
    where TItem : class
{
    private readonly BoundItems<TItem, GanttDependencyKey> bound;

    private readonly Dictionary<GanttDependencyKey, TItem> items = [];

    private readonly Dictionary<GanttDependencyKey, (TItem Item, int Index)> incoming = [];

    private readonly ConditionalWeakTable<GanttDependency, TItem> remembered = [];

    private BoundId<TItem>? predecessor;

    private BoundId<TItem>? successor;

    private BoundSlot<TItem, GanttDependencyType>? type;

    private BoundSlot<TItem, double>? lag;

    private BoundSlot<TItem, GanttLagUnit>? lagUnit;

    internal GanttDependencyBinding(BindingHub hub, string listName, Func<IList<TItem>?> source) =>
        bound = new BoundItems<TItem, GanttDependencyKey>(hub, listName, "dependencies", source);

    public Func<TItem>? Create { get; set; }

    IBoundItems IBindingSide.Items => bound;

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, string?>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, int>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, long>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Predecessor(Expression<Func<TItem, Guid>> property) => Set(out predecessor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, string?>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, int>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, long>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Successor(Expression<Func<TItem, Guid>> property) => Set(out successor, BoundId<TItem>.Of(property));

    public GanttDependencyBinding<TItem> Type(Expression<Func<TItem, GanttDependencyType>> property) => Set(out type, BoundSlot<TItem, GanttDependencyType>.Of(property));

    public GanttDependencyBinding<TItem> Lag(Expression<Func<TItem, int>> property) =>
        Set(out lag, BoundSlot<TItem, double>.Of(property, static x => x, static (x, _) => (int)Math.Round(x, MidpointRounding.AwayFromZero)));

    public GanttDependencyBinding<TItem> Lag(Expression<Func<TItem, double>> property) => Set(out lag, BoundSlot<TItem, double>.Of(property));

    public GanttDependencyBinding<TItem> LagUnit(Expression<Func<TItem, GanttLagUnit>> property) => Set(out lagUnit, BoundSlot<TItem, GanttLagUnit>.Of(property));

    internal void Validate()
    {
        if ((predecessor is null) || (successor is null))
        {
            throw new InvalidOperationException("The dependencies need the properties of Predecessor and Successor.");
        }

        BindingItems.RequireConstructor(Create);
        string?[] names = [predecessor.Name, successor.Name, type?.Name, lag?.Name, lagUnit?.Name];
        bound.Names.UnionWith(names.OfType<string>());
    }

    List<GanttDependency> IDependencySide.Read()
    {
        var next = bound.Source;
        var read = new List<(TItem Item, GanttDependencyKey Key)>();
        var result = new List<GanttDependency>();
        var index = 0;
        foreach (var item in next ?? [])
        {
            var dependency = ReadDependency(item, index);
            result.Add(dependency);
            read.Add((item, dependency.Key));
            index++;
        }

        bound.Load(next, read);
        return result;
    }

    BindingRefusal? IBindingSide.Check(IElementReader before, IElementReader after, ChangeSet changes)
    {
        if (((changes.Dependencies.Added.Count > 0) || (changes.Dependencies.Deleted.Count > 0)) && !bound.CanChange)
        {
            return BindingRefusal.ReadOnly("dependencies");
        }

        foreach (var key in changes.Dependencies.Added)
        {
            if (!predecessor!.CanHold(key.PredecessorId))
            {
                return BindingRefusal.Id(key.PredecessorId, predecessor.Name);
            }

            if (!successor!.CanHold(key.SuccessorId))
            {
                return BindingRefusal.Id(key.SuccessorId, successor.Name);
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) =>
        !predecessor!.CanHold(taskId) ? BindingRefusal.Id(taskId, predecessor.Name) : !successor!.CanHold(taskId) ? BindingRefusal.Id(taskId, successor.Name) : null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) => null;

    void IBindingSide.Rebind(GanttSnapshot snapshot)
    {
        items.Clear();
        incoming.Clear();
        foreach (var (item, key) in bound.Bind())
        {
            items.Add(key, item);
            WriteDependency(item, Find(snapshot, key)!);
        }
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        var left = new List<TItem>();
        foreach (var key in e.DeletedDependencies.Concat(e.UpdatedDependencies.Where(incoming.ContainsKey)))
        {
            if (items.Remove(key, out var item))
            {
                remembered.AddOrUpdate(Find(e.Before, key)!, item);
                left.Add(item);
            }
        }

        foreach (var (key, (item, index)) in incoming)
        {
            items[key] = item;
            bound.Track(item, key, index);
        }

        incoming.Clear();
        foreach (var item in left.Where(x => !ReferenceEquals(items.GetValueOrDefault(bound.KeyOf(x)), x)))
        {
            bound.Remove(item);
        }

        foreach (var key in e.AddedDependencies)
        {
            if (Find(e.After, key) is not { } dependency)
            {
                continue;
            }

            if (items.TryGetValue(key, out var arrived))
            {
                WriteDependency(arrived, dependency);
            }
            else if (bound.CanChange)
            {
                var item = remembered.TryGetValue(dependency, out var kept) && !bound.Contains(kept) ? kept : BindingItems.New(Create);
                items[key] = item;
                bound.Track(item, key);
                WriteDependency(item, dependency);
                bound.Add(item);
            }
        }

        foreach (var key in e.UpdatedDependencies)
        {
            if (items.TryGetValue(key, out var item) && (Find(e.After, key) is { } dependency))
            {
                remembered.AddOrUpdate(Find(e.Before, key)!, item);
                if (!bound.IsWaiting(item))
                {
                    WriteDependency(item, dependency);
                }
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        foreach (var key in after.GetPredecessors(change.NewId).Concat(after.GetSuccessors(change.NewId)).Select(static x => x.Key))
        {
            if (!items.Remove(new GanttDependencyKey(Before(key.PredecessorId, change), Before(key.SuccessorId, change)), out var item))
            {
                continue;
            }

            items[key] = item;
            bound.Track(item, key);
            if (Is(predecessor!.Read(item), change.OldId))
            {
                predecessor.Write(item, change.NewId);
            }

            if (Is(successor!.Read(item), change.OldId))
            {
                successor.Write(item, change.NewId);
            }
        }
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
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

        foreach (var key in taken.Removed.Select(bound.KeyOf).Where(x => editor.FindDependency(x) is not null))
        {
            editor.RemoveDependency(key);
        }

        var replaced = new List<GanttDependency>();
        var added = new List<(TItem Item, int Index, GanttDependency Dependency)>();
        foreach (var item in taken.Changed)
        {
            var key = bound.KeyOf(item);
            var index = bound.IndexOf(item);
            var dependency = ReadDependency(item, index);
            var exists = editor.FindDependency(key) is not null;
            if (dependency.Key != key)
            {
                added.Add((item, index, dependency));
                if (exists)
                {
                    editor.RemoveDependency(key);
                }
            }
            else if (exists)
            {
                replaced.Add(dependency);
            }
        }

        foreach (var dependency in replaced)
        {
            editor.ReplaceDependency(dependency);
        }

        added.AddRange(taken.Arrived.Select(x => (x.Item, x.Index, ReadDependency(x.Item, x.Index))));
        foreach (var (item, index, dependency) in added)
        {
            editor.AddDependency(dependency);
            incoming[dependency.Key] = (item, index);
        }
    }

    void IBindingSide.EndApply(bool applied) => incoming.Clear();

    void IBindingSide.Detach()
    {
        bound.Detach();
        items.Clear();
        incoming.Clear();
    }

    private static GanttDependency? Find(GanttSnapshot snapshot, GanttDependencyKey key) => snapshot.FindDependency(key.PredecessorId, key.SuccessorId);

    private static bool Is(string? value, string id) => String.Equals(value, id, StringComparison.Ordinal);

    private static string Before(string value, GanttIdChange change) => Is(value, change.NewId) ? change.OldId : value;

    private GanttDependencyBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

    private GanttDependency ReadDependency(TItem item, int index) =>
        new()
        {
            PredecessorId = predecessor!.Read(item) ?? throw new GanttException($"The dependency at {index} in the list has no predecessor."),
            SuccessorId = successor!.Read(item) ?? throw new GanttException($"The dependency at {index} in the list has no successor."),
            Type = type?.Read(item) ?? GanttDependencyType.FinishToStart,
            Lag = new GanttLag(lag?.Read(item) ?? 0, lagUnit?.Read(item) ?? GanttLagUnit.WorkingDays)
        };

    private void WriteDependency(TItem item, GanttDependency dependency)
    {
        predecessor!.Write(item, dependency.PredecessorId);
        successor!.Write(item, dependency.SuccessorId);
        type?.Write(item, dependency.Type);
        lag?.Write(item, dependency.Lag.Value);
        lagUnit?.Write(item, dependency.Lag.Unit);
    }
}
