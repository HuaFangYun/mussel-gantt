namespace MusselGantt;

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttResourceBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : IResourceSide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly BoundItems<TItem, string> bound;

    private readonly Dictionary<string, TItem> items = new(StringComparer.Ordinal);

    private readonly Dictionary<string, TItem> pending = new(StringComparer.Ordinal);

    private readonly Dictionary<string, (TItem Item, int Index)> incoming = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttResource, TItem> remembered = [];

    private BoundId<TItem>? id;

    private BoundSlot<TItem, string?>? name;

    private BoundSlot<TItem, string?>? color;

    private BoundId<TItem>? calendar;

    private BoundSlot<TItem, int>? maxUnits;

    private BoundId<TItem>? parent;

    internal GanttResourceBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
    {
        this.hub = hub;
        bound = new BoundItems<TItem, string>(hub, listName, "resources", source);
    }

    public Func<TItem>? Create { get; set; }

    IBoundItems IBindingSide.Items => bound;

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
        string?[] names = [id.Name, name?.Name, color?.Name, calendar?.Name, maxUnits?.Name, parent?.Name];
        bound.Names.UnionWith(names.OfType<string>());
    }

    List<GanttResource> IResourceSide.Read(GanttSnapshot current)
    {
        var next = bound.Source;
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

        bound.Load(next, read);
        return result;
    }

    string IResourceSide.NewId()
    {
        if (!bound.CanChange)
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

    BindingRefusal? IBindingSide.Check(IElementReader before, IElementReader after, ChangeSet changes)
    {
        if (((changes.Resources.Added.Count > 0) || (changes.Resources.Deleted.Count > 0)) && !bound.CanChange)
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
        items.Clear();
        pending.Clear();
        incoming.Clear();
        foreach (var (item, resourceId) in bound.Bind())
        {
            items.Add(resourceId, item);
            WriteResource(item, snapshot.FindResource(resourceId)!);
        }
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var resourceId in e.DeletedResources)
        {
            Leave(e.Before, resourceId);
        }

        foreach (var resourceId in e.AddedResources)
        {
            if (e.After.FindResource(resourceId) is not { } resource)
            {
                continue;
            }

            if (Arrive(resourceId))
            {
                WriteResource(items[resourceId], resource);
            }
            else if (bound.CanChange)
            {
                var item = pending.Remove(resourceId, out var created) ? created : remembered.TryGetValue(resource, out var kept) && !bound.Contains(kept) ? kept : BindingItems.New(Create);
                items[resourceId] = item;
                bound.Track(item, resourceId);
                WriteResource(item, resource);
                bound.Insert(InsertPosition(e.After, resourceId), item);
            }
        }

        foreach (var resourceId in e.UpdatedResources)
        {
            if (incoming.ContainsKey(resourceId))
            {
                Leave(e.Before, resourceId);
                Arrive(resourceId);
            }

            if (items.TryGetValue(resourceId, out var item) && (e.After.FindResource(resourceId) is { } resource))
            {
                remembered.AddOrUpdate(e.Before.FindResource(resourceId)!, item);
                if (!bound.IsWaiting(item))
                {
                    WriteResource(item, resource);
                }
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
        bound.Track(item, change.NewId);
        id!.Write(item, change.NewId);
        foreach (var child in parent is not null ? after.GetChildResources(change.NewId) : [])
        {
            if (items.TryGetValue(child.Id, out var childItem) && String.Equals(parent!.Read(childItem), change.OldId, StringComparison.Ordinal))
            {
                parent.Write(childItem, change.NewId);
            }
        }
    }

    void IBindingSide.ApplyRenames()
    {
        var renames = new List<(string OldId, string NewId)>();
        foreach (var item in bound.Waiting)
        {
            var known = bound.KeyOf(item);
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
        if (bound.Take() is not { } taken)
        {
            return;
        }

        var removed = bound.TakeReplacements(taken, items, id!.Read);
        if (removed.Count > 0)
        {
            editor.DeleteResources(removed);
        }

        (int Index, string? Id) next = (bound.Count, null);
        foreach (var (item, index) in taken.Arrived.AsEnumerable().Reverse())
        {
            var resourceId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The resource at {index} in the list has no ID.");
            if (editor.HasResource(resourceId))
            {
                throw new GanttException($"The resource '{resourceId}' already exists.");
            }

            editor.AddResource(ReadResource(item, resourceId, null) with { ParentId = null }, NextId(editor, index, next));
            incoming[resourceId] = (item, index);
            next = (index, resourceId);
        }

        var replaced = new List<GanttResource>();
        foreach (var item in taken.Changed)
        {
            var resourceId = bound.KeyOf(item);
            if (editor.FindResource(resourceId) is { } existing)
            {
                replaced.Add(ReadResource(item, resourceId, existing));
            }
        }

        foreach (var (resourceId, (item, _)) in incoming)
        {
            if (ReadResource(item, resourceId, null).ParentId is { } parentId)
            {
                replaced.Add(editor.FindResource(resourceId)! with { ParentId = parentId });
            }
        }

        editor.ReplaceResources(replaced);
    }

    void IBindingSide.EndApply(bool applied) => incoming.Clear();

    void IBindingSide.Detach()
    {
        bound.Detach();
        items.Clear();
        pending.Clear();
        incoming.Clear();
    }

    private GanttResourceBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
        where TSlot : class
    {
        slot = value;
        return this;
    }

    private string? NextId(SnapshotEditor editor, int index, (int Index, string? Id) next)
    {
        for (var i = index + 1; i < next.Index; i++)
        {
            if (bound.TryGetKey(bound[i], out var resourceId) && editor.HasResource(resourceId))
            {
                return resourceId;
            }
        }

        return next.Id;
    }

    private void Leave(GanttSnapshot before, string resourceId)
    {
        if (items.Remove(resourceId, out var item))
        {
            remembered.AddOrUpdate(before.FindResource(resourceId)!, item);
            bound.Remove(item);
        }
    }

    private bool Arrive(string resourceId)
    {
        if (!incoming.Remove(resourceId, out var arrived))
        {
            return false;
        }

        items[resourceId] = arrived.Item;
        bound.Track(arrived.Item, resourceId, arrived.Index);
        return true;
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
            if (PositionOf(resources[i].Id) is var position and >= 0)
            {
                return position + 1;
            }
        }

        for (var i = at + 1; i < resources.Length; i++)
        {
            if (PositionOf(resources[i].Id) is var position and >= 0)
            {
                return position;
            }
        }

        return bound.Count;
    }

    private int PositionOf(string resourceId) => items.TryGetValue(resourceId, out var item) ? bound.IndexOf(item) : -1;
}
