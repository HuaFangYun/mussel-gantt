namespace MusselGantt;

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttResourceBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IResourceSide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly string listName;

    private readonly Func<IList<TItem>?> source;

    private readonly Dictionary<string, TItem> items = new(StringComparer.Ordinal);

    private readonly Dictionary<TItem, string> ids = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<string, TItem> pending = new(StringComparer.Ordinal);

    private readonly Dictionary<string, TItem> incoming = new(StringComparer.Ordinal);

    private readonly HashSet<TItem> dirty = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<string> names = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttResource, TItem> remembered = [];

    private List<(TItem Item, string Id)> loaded = [];

    private IList<TItem>? loadedList;

    private IList<TItem>? list;

    private INotifyCollectionChanged? observed;

    private bool membership;

    private bool all;

    private BoundId<TItem>? id;

    private BoundSlot<TItem, string?>? name;

    private BoundSlot<TItem, string?>? color;

    private BoundId<TItem>? calendar;

    private BoundSlot<TItem, int>? maxUnits;

    private BoundId<TItem>? parent;

    internal GanttResourceBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
    {
        this.hub = hub;
        this.listName = listName;
        this.source = source;
    }

    public Func<TItem>? Create { get; set; }

    string IBindingSide.ListName => listName;

    bool IBindingSide.ListReplaced => !ReferenceEquals(list, source());

    bool IBindingSide.CanChangeItems => CanChangeItems;

    bool IBindingSide.IsDirty => membership || all || (dirty.Count > 0);

    private bool CanChangeItems => list is { IsReadOnly: false };

    public GanttResourceBinding<TItem> Id(Expression<Func<TItem, string?>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Id(Expression<Func<TItem, int>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Id(Expression<Func<TItem, long>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Id(Expression<Func<TItem, Guid>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Name(Expression<Func<TItem, string?>> property) => Set(out name, BoundSlot<TItem, string?>.Of(property));

    public GanttResourceBinding<TItem> Color(Expression<Func<TItem, string?>> property) => Set(out color, BoundSlot<TItem, string?>.Of(property));

    public GanttResourceBinding<TItem> Calendar(Expression<Func<TItem, string?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Calendar(Expression<Func<TItem, int?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Calendar(Expression<Func<TItem, long?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Calendar(Expression<Func<TItem, Guid?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> MaxUnits(Expression<Func<TItem, int>> property) => Set(out maxUnits, BoundSlot<TItem, int>.Of(property));

    public GanttResourceBinding<TItem> Parent(Expression<Func<TItem, string?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Parent(Expression<Func<TItem, int?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Parent(Expression<Func<TItem, long?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttResourceBinding<TItem> Parent(Expression<Func<TItem, Guid?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    internal void Validate()
    {
        if (id is null)
        {
            throw new InvalidOperationException("The resources need the property of Id.");
        }

        BindingItems.RequireConstructor(Create);
        string?[] bound = [id.Name, name?.Name, color?.Name, calendar?.Name, maxUnits?.Name, parent?.Name];
        names.UnionWith(bound.OfType<string>());
    }

    List<GanttResource> IResourceSide.Read(GanttSnapshot current)
    {
        var next = source();
        var read = new List<(TItem Item, string Id)>();
        var result = new List<GanttResource>();
        var index = 0;
        foreach (var item in next ?? [])
        {
            var resourceId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The resource at {index} in the list has no ID.");
            result.Add(ReadResource(item, resourceId, current.FindResource(resourceId)));
            read.Add((item, resourceId));
            index++;
        }

        loaded = read;
        loadedList = next;
        return result;
    }

    string IResourceSide.NewId()
    {
        if (!CanChangeItems)
        {
            return GanttIds.Create();
        }

        var item = BindingItems.New(Create);
        var resourceId = id!.Read(item);
        if (resourceId is null)
        {
            resourceId = id.Create() ?? throw new GanttException("The new resource has no ID.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            hub.Run(() => id.Write(item, resourceId));
        }

        if (items.ContainsKey(resourceId) || pending.ContainsKey(resourceId) || (hub.Gantt.Snapshot.FindResource(resourceId) is not null))
        {
            throw new GanttException($"The resource '{resourceId}' already exists.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
        }

        pending[resourceId] = item;
        return resourceId;
    }

    BindingRefusal? IBindingSide.Check(GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        if (((changes.Resources.Added.Count > 0) || (changes.Resources.Deleted.Count > 0)) && !CanChangeItems)
        {
            return BindingRefusal.ReadOnly("resources");
        }

        foreach (var resourceId in changes.Resources.Added)
        {
            if (!pending.ContainsKey(resourceId) && !id!.CanHold(resourceId))
            {
                return BindingRefusal.Id(resourceId, id.Name);
            }
        }

        if (calendar is not null)
        {
            foreach (var resourceId in changes.Resources.Added.Concat(changes.Resources.Updated.Keys))
            {
                if ((after.FindResource(resourceId)?.CalendarId is { } calendarId) && !calendar.CanHold(calendarId))
                {
                    return BindingRefusal.Id(calendarId, calendar.Name);
                }
            }
        }

        if (parent is not null)
        {
            foreach (var resourceId in changes.Resources.Added.Concat(changes.Resources.Updated.Keys))
            {
                if ((after.FindResource(resourceId)?.ParentId is { } parentId) && !parent.CanHold(parentId))
                {
                    return BindingRefusal.Id(parentId, parent.Name);
                }
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) => null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) =>
        !id!.CanHold(resourceId) ? BindingRefusal.Id(resourceId, id.Name) : (parent is not null) && !parent.CanHold(resourceId) ? BindingRefusal.Id(resourceId, parent.Name) : null;

    void IBindingSide.Rebind(GanttSnapshot snapshot)
    {
        UntrackAll();
        pending.Clear();
        incoming.Clear();
        membership = false;
        all = false;
        list = loadedList;
        loadedList = null;
        Observe(list);
        foreach (var (item, resourceId) in loaded)
        {
            Track(item, resourceId);
            var resource = snapshot.FindResource(resourceId)!;
            remembered.AddOrUpdate(resource, item);
            WriteResource(item, resource);
        }

        loaded = [];
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var resourceId in e.DeletedResources)
        {
            if ((Untrack(resourceId) is { } item) && CanChangeItems)
            {
                BindingItems.Remove(list!, item);
            }
        }

        foreach (var resourceId in e.AddedResources)
        {
            if (e.After.FindResource(resourceId) is not { } resource)
            {
                continue;
            }

            if (incoming.Remove(resourceId, out var arrived))
            {
                Track(arrived, resourceId);
                remembered.AddOrUpdate(resource, arrived);
                WriteResource(arrived, resource);
                continue;
            }

            if (CanChangeItems)
            {
                var item = pending.Remove(resourceId, out var created) ? created : remembered.TryGetValue(resource, out var kept) ? kept : BindingItems.New(Create);
                Track(item, resourceId);
                remembered.AddOrUpdate(resource, item);
                WriteResource(item, resource);
                list!.Insert(InsertPosition(e.After, resourceId), item);
            }
        }

        foreach (var resourceId in e.UpdatedResources)
        {
            if (incoming.Remove(resourceId, out var arrived))
            {
                Untrack(resourceId);
                Track(arrived, resourceId);
            }

            if (items.TryGetValue(resourceId, out var item) && !dirty.Contains(item) && (e.After.FindResource(resourceId) is { } resource))
            {
                remembered.AddOrUpdate(resource, item);
                WriteResource(item, resource);
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
        if (!items.Remove(change.OldId, out var item))
        {
            return;
        }

        items[change.NewId] = item;
        ids[item] = change.NewId;
        id!.Write(item, change.NewId);
        remembered.AddOrUpdate(after.FindResource(change.NewId)!, item);
        foreach (var child in after.ChildResourcesOf(change.NewId))
        {
            if (items.TryGetValue(child.Id, out var childItem))
            {
                if ((parent is not null) && String.Equals(parent.Read(childItem), change.OldId, StringComparison.Ordinal))
                {
                    parent.Write(childItem, change.NewId);
                }

                remembered.AddOrUpdate(child, childItem);
            }
        }
    }

    void IBindingSide.MarkAll() => all = true;

    void IBindingSide.ApplyRenames()
    {
        var renames = new List<(string OldId, string NewId)>();
        IEnumerable<TItem> candidates = all ? ids.Keys : dirty;
        foreach (var item in candidates)
        {
            var known = ids[item];
            var now = id!.Read(item) ?? throw new GanttException($"The resource '{known}' has no ID.");
            if (!String.Equals(now, known, StringComparison.Ordinal))
            {
                renames.Add((known, now));
            }
        }

        foreach (var (oldId, newId) in renames)
        {
            hub.Gantt.RenameResource(oldId, newId);
        }
    }

    void IBindingSide.Apply(SnapshotEditor editor)
    {
        var scan = membership || all;
        List<TItem> changed = all ? [.. ids.Keys] : [.. dirty];
        membership = false;
        all = false;
        dirty.Clear();
        if (!scan && (changed.Count == 0))
        {
            return;
        }

        var current = list ?? [];
        var present = new HashSet<TItem>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < current.Count; i++)
        {
            if (!present.Add(current[i]))
            {
                throw new GanttException($"The item at {i} in the list of the resources appears more than once.");
            }
        }

        if (scan)
        {
            var removed = ids.Where(x => !present.Contains(x.Key)).Select(static x => x.Value).ToList();
            TakeReplacements(editor, current, removed, changed);
            if (removed.Count > 0)
            {
                editor.DeleteResources(removed);
            }
        }

        string? nextId = null;
        for (var i = current.Count - 1; scan && (i >= 0); i--)
        {
            var item = current[i];
            if (ids.TryGetValue(item, out var known))
            {
                nextId = editor.HasResource(known) ? known : nextId;
                continue;
            }

            var resourceId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The resource at {i} in the list has no ID.");
            if (editor.HasResource(resourceId))
            {
                throw new GanttException($"The resource '{resourceId}' already exists.");
            }

            editor.AddResource(ReadResource(item, resourceId, null) with { ParentId = null }, nextId);
            incoming[resourceId] = item;
            nextId = resourceId;
        }

        var replaced = new List<GanttResource>();
        foreach (var item in changed)
        {
            if (present.Contains(item) && ids.TryGetValue(item, out var resourceId) && (editor.FindResource(resourceId) is { } existing))
            {
                replaced.Add(ReadResource(item, resourceId, existing));
            }
        }

        foreach (var (resourceId, item) in incoming)
        {
            if (ReadResource(item, resourceId, null).ParentId is { } parentId)
            {
                replaced.Add(editor.FindResource(resourceId)! with { ParentId = parentId });
            }
        }

        editor.ReplaceResources(replaced);
    }

    void IBindingSide.EndApply(bool applied)
    {
        incoming.Clear();
        if (!applied)
        {
            dirty.Clear();
            membership = false;
            all = false;
        }
    }

    void IBindingSide.Detach()
    {
        UntrackAll();
        pending.Clear();
        incoming.Clear();
        membership = false;
        all = false;
        Observe(null);
        list = null;
        loadedList = null;
    }

    private GanttResourceBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

    private void Observe(IEnumerable<TItem>? next)
    {
        var notifier = next as INotifyCollectionChanged;
        if (ReferenceEquals(observed, notifier))
        {
            return;
        }

        if (observed is not null)
        {
            observed.CollectionChanged -= OnListChanged;
        }

        observed = notifier;
        if (observed is not null)
        {
            observed.CollectionChanged += OnListChanged;
        }
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (hub.IsWriting)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            hub.RequestReload();
            return;
        }

        membership = true;
        hub.Sync();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (hub.IsWriting || (sender is not TItem item) || !ids.ContainsKey(item))
        {
            return;
        }

        if (!String.IsNullOrEmpty(e.PropertyName) && !names.Contains(e.PropertyName))
        {
            return;
        }

        dirty.Add(item);
        hub.Sync();
    }

    private void TakeReplacements(SnapshotEditor editor, IEnumerable<TItem> current, List<string> removed, List<TItem> changed)
    {
        if (removed.Count == 0)
        {
            return;
        }

        var gone = new HashSet<string>(removed, StringComparer.Ordinal);
        foreach (var item in current)
        {
            if (!ids.ContainsKey(item) && (id!.Read(item) is { } resourceId) && gone.Remove(resourceId))
            {
                Untrack(resourceId);
                Track(item, resourceId);
                if (editor.FindResource(resourceId) is { } resource)
                {
                    remembered.AddOrUpdate(resource, item);
                }

                changed.Add(item);
            }
        }

        removed.RemoveAll(x => !gone.Contains(x));
    }

    private void Track(TItem item, string resourceId)
    {
        items[resourceId] = item;
        if (ids.TryAdd(item, resourceId))
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged += OnItemChanged;
            }
        }
        else
        {
            ids[item] = resourceId;
        }
    }

    private TItem? Untrack(string resourceId)
    {
        if (!items.Remove(resourceId, out var item))
        {
            return null;
        }

        ids.Remove(item);
        dirty.Remove(item);
        if (item is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged -= OnItemChanged;
        }

        return item;
    }

    private void UntrackAll()
    {
        foreach (var item in ids.Keys)
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged -= OnItemChanged;
            }
        }

        items.Clear();
        ids.Clear();
        dirty.Clear();
    }

    private GanttResource ReadResource(TItem item, string resourceId, GanttResource? existing)
    {
        var resource = existing ?? new GanttResource { Id = resourceId };
        return resource with
        {
            Id = resourceId,
            Name = name is null ? resource.Name : name.Read(item) ?? string.Empty,
            Color = color is null ? resource.Color : color.Read(item),
            CalendarId = calendar is null ? resource.CalendarId : calendar.Read(item),
            MaxUnits = maxUnits?.Read(item) ?? resource.MaxUnits,
            ParentId = parent is null ? resource.ParentId : parent.Read(item)
        };
    }

    private void WriteResource(TItem item, GanttResource resource)
    {
        id!.Write(item, resource.Id);
        name?.Write(item, resource.Name);
        color?.Write(item, resource.Color);
        calendar?.Write(item, resource.CalendarId);
        maxUnits?.Write(item, resource.MaxUnits);
        parent?.Write(item, resource.ParentId);
    }

    private int InsertPosition(GanttSnapshot snapshot, string resourceId)
    {
        var resources = snapshot.Resources;
        var at = 0;
        while ((at < resources.Length) && !String.Equals(resources[at].Id, resourceId, StringComparison.Ordinal))
        {
            at++;
        }

        for (var i = at - 1; i >= 0; i--)
        {
            if (items.TryGetValue(resources[i].Id, out var previous) && (BindingItems.IndexOf(list!, previous) is var position and >= 0))
            {
                return position + 1;
            }
        }

        for (var i = at + 1; i < resources.Length; i++)
        {
            if (items.TryGetValue(resources[i].Id, out var next) && (BindingItems.IndexOf(list!, next) is var position and >= 0))
            {
                return position;
            }
        }

        return list!.Count;
    }
}
