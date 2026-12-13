namespace MusselGantt;

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttTaskBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : ITaskSide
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

    private readonly ConditionalWeakTable<GanttTask, TItem> remembered = [];

    private List<(TItem Item, string Id)> loaded = [];

    private IList<TItem>? loadedList;

    private IList<TItem>? list;

    private INotifyCollectionChanged? observed;

    private bool membership;

    private bool all;

    private BoundId<TItem>? id;

    private BoundSlot<TItem, string?>? name;

    private BoundSlot<TItem, GanttTaskKind>? kind;

    private BoundSlot<TItem, DateTime>? start;

    private BoundSlot<TItem, DateTime>? finish;

    private BoundSlot<TItem, DateTime?>? deadline;

    private BoundSlot<TItem, int>? progress;

    private BoundSlot<TItem, GanttTaskMode>? mode;

    private BoundSlot<TItem, GanttConstraintType?>? constraintType;

    private BoundSlot<TItem, DateTime?>? constraintDate;

    private BoundDateParts dateParts;

    private BoundId<TItem>? parent;

    private BoundSlot<TItem, int>? order;

    private BoundSlot<TItem, string?>? notes;

    private BoundSlot<TItem, string?>? color;

    private BoundId<TItem>? calendar;

    private BoundSlot<TItem, bool>? ignoreResourceCalendars;

    internal GanttTaskBinding(BindingHub hub, string listName, Func<IList<TItem>?> source)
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

    public GanttTaskBinding<TItem> Id(Expression<Func<TItem, string?>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Id(Expression<Func<TItem, int>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Id(Expression<Func<TItem, long>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Id(Expression<Func<TItem, Guid>> property) => Set(out id, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Name(Expression<Func<TItem, string?>> property) => Set(out name, BoundSlot<TItem, string?>.Of(property));

    public GanttTaskBinding<TItem> Kind(Expression<Func<TItem, GanttTaskKind>> property) => Set(out kind, BoundSlot<TItem, GanttTaskKind>.Of(property));

    public GanttTaskBinding<TItem> Start(Expression<Func<TItem, DateOnly>> property) =>
        Set(out start, BoundSlot<TItem, DateTime>.Of(property, BoundDates.ToDateTime, static (x, _) => BoundDates.ToDate(x)), BoundDateParts.Start, true);

    public GanttTaskBinding<TItem> Start(Expression<Func<TItem, DateTime>> property) => Set(out start, BoundSlot<TItem, DateTime>.Of(property), BoundDateParts.Start, false);

    public GanttTaskBinding<TItem> Finish(Expression<Func<TItem, DateOnly>> property) =>
        Set(out finish, BoundSlot<TItem, DateTime>.Of(property, BoundDates.ToDateTime, static (x, _) => BoundDates.ToDate(x)), BoundDateParts.Finish, true);

    public GanttTaskBinding<TItem> Finish(Expression<Func<TItem, DateTime>> property) => Set(out finish, BoundSlot<TItem, DateTime>.Of(property), BoundDateParts.Finish, false);

    public GanttTaskBinding<TItem> Deadline(Expression<Func<TItem, DateOnly?>> property) =>
        Set(out deadline, BoundSlot<TItem, DateTime?>.Of(property, BoundDates.ToDateTime, static (x, _) => BoundDates.ToDate(x)), BoundDateParts.Deadline, true);

    public GanttTaskBinding<TItem> Deadline(Expression<Func<TItem, DateTime?>> property) =>
        Set(out deadline, BoundSlot<TItem, DateTime?>.Of(property), BoundDateParts.Deadline, false);

    public GanttTaskBinding<TItem> Progress(Expression<Func<TItem, int>> property) => Set(out progress, BoundSlot<TItem, int>.Of(property));

    public GanttTaskBinding<TItem> Mode(Expression<Func<TItem, GanttTaskMode>> property) => Set(out mode, BoundSlot<TItem, GanttTaskMode>.Of(property));

    public GanttTaskBinding<TItem> Constraint(Expression<Func<TItem, GanttConstraintType?>> type, Expression<Func<TItem, DateOnly?>> date)
    {
        constraintType = BoundSlot<TItem, GanttConstraintType?>.Of(type);
        constraintDate = BoundSlot<TItem, DateTime?>.Of(date, BoundDates.ToDateTime, static (x, _) => BoundDates.ToDate(x));
        dateParts |= BoundDateParts.Constraint;
        return this;
    }

    public GanttTaskBinding<TItem> Constraint(Expression<Func<TItem, GanttConstraintType?>> type, Expression<Func<TItem, DateTime?>> date)
    {
        constraintType = BoundSlot<TItem, GanttConstraintType?>.Of(type);
        constraintDate = BoundSlot<TItem, DateTime?>.Of(date);
        dateParts &= ~BoundDateParts.Constraint;
        return this;
    }

    public GanttTaskBinding<TItem> Parent(Expression<Func<TItem, string?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Parent(Expression<Func<TItem, int?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Parent(Expression<Func<TItem, long?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Parent(Expression<Func<TItem, Guid?>> property) => Set(out parent, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Order(Expression<Func<TItem, int>> property) => Set(out order, BoundSlot<TItem, int>.Of(property));

    public GanttTaskBinding<TItem> Notes(Expression<Func<TItem, string?>> property) => Set(out notes, BoundSlot<TItem, string?>.Of(property));

    public GanttTaskBinding<TItem> Color(Expression<Func<TItem, string?>> property) => Set(out color, BoundSlot<TItem, string?>.Of(property));

    public GanttTaskBinding<TItem> Calendar(Expression<Func<TItem, string?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Calendar(Expression<Func<TItem, int?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Calendar(Expression<Func<TItem, long?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> Calendar(Expression<Func<TItem, Guid?>> property) => Set(out calendar, BoundId<TItem>.Of(property));

    public GanttTaskBinding<TItem> IgnoreResourceCalendars(Expression<Func<TItem, bool>> property) => Set(out ignoreResourceCalendars, BoundSlot<TItem, bool>.Of(property));

    internal void Validate()
    {
        if ((id is null) || (start is null) || (finish is null))
        {
            throw new InvalidOperationException("The tasks need the properties of Id, Start and Finish.");
        }

        BindingItems.RequireConstructor(Create);
        string?[] bound = [id.Name, name?.Name, kind?.Name, start.Name, finish.Name, deadline?.Name, progress?.Name, mode?.Name, constraintType?.Name, constraintDate?.Name, parent?.Name, order?.Name, notes?.Name, color?.Name, calendar?.Name, ignoreResourceCalendars?.Name];
        names.UnionWith(bound.OfType<string>());
    }

    List<GanttTask> ITaskSide.Read(GanttSnapshot current)
    {
        var next = source();
        var read = new List<(TItem Item, string Id)>();
        var tasks = new Dictionary<string, GanttTask>(StringComparer.Ordinal);
        var children = new Dictionary<string, List<(int Order, int Index, string Id)>>(StringComparer.Ordinal);
        var roots = new List<(int Order, int Index, string Id)>();
        var index = 0;
        foreach (var item in next ?? [])
        {
            var taskId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The task at {index} in the list has no ID.");
            var task = ReadTask(item, taskId, current.Find(taskId), current.WorkOf);
            if (!tasks.TryAdd(taskId, task))
            {
                throw new GanttException($"The task '{taskId}' already exists.");
            }

            read.Add((item, taskId));
            var entry = (order?.Read(item) ?? 0, index, taskId);
            if (task.ParentId is { } parentId)
            {
                if (!children.TryGetValue(parentId, out var siblings))
                {
                    siblings = [];
                    children[parentId] = siblings;
                }

                siblings.Add(entry);
            }
            else
            {
                roots.Add(entry);
            }

            index++;
        }

        if (children.Keys.FirstOrDefault(x => !tasks.ContainsKey(x)) is { } missing)
        {
            throw new GanttException($"The task '{missing}' does not exist.");
        }

        var result = new List<GanttTask>(tasks.Count);
        var stack = new Stack<string>();
        foreach (var root in roots.OrderBy(static x => x.Order).ThenBy(static x => x.Index).Reverse())
        {
            stack.Push(root.Id);
        }

        while (stack.Count > 0)
        {
            var taskId = stack.Pop();
            var task = tasks[taskId];
            if (children.TryGetValue(taskId, out var siblings))
            {
                task = AsGroup(task);
                foreach (var child in siblings.OrderBy(static x => x.Order).ThenBy(static x => x.Index).Reverse())
                {
                    stack.Push(child.Id);
                }
            }

            result.Add(task);
        }

        if (result.Count < tasks.Count)
        {
            throw new GanttException($"The parents of the task '{tasks.Keys.First(x => !result.Exists(y => String.Equals(y.Id, x, StringComparison.Ordinal)))}' make a cycle.");
        }

        loaded = read;
        loadedList = next;
        return result;
    }

    string ITaskSide.NewId()
    {
        if (!CanChangeItems)
        {
            return GanttIds.Create();
        }

        var item = BindingItems.New(Create);
        var taskId = id!.Read(item);
        if (taskId is null)
        {
            taskId = id.Create() ?? throw new GanttException("The new task has no ID.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            hub.Run(() => id.Write(item, taskId));
        }

        if (items.ContainsKey(taskId) || pending.ContainsKey(taskId) || hub.Gantt.Snapshot.Contains(taskId))
        {
            throw new GanttException($"The task '{taskId}' already exists.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
        }

        pending[taskId] = item;
        return taskId;
    }

    BindingRefusal? IBindingSide.Check(GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        if (((changes.Tasks.Added.Count > 0) || (changes.Tasks.Deleted.Count > 0)) && !CanChangeItems)
        {
            return BindingRefusal.ReadOnly("tasks");
        }

        foreach (var taskId in changes.Tasks.Added)
        {
            if (!pending.ContainsKey(taskId) && !id!.CanHold(taskId))
            {
                return BindingRefusal.Id(taskId, id.Name);
            }
        }

        if (parent is not null)
        {
            foreach (var taskId in changes.Tasks.Added.Concat(changes.Tasks.Updated.Keys))
            {
                if ((after.Find(taskId)?.ParentId is { } parentId) && !parent.CanHold(parentId))
                {
                    return BindingRefusal.Id(parentId, parent.Name);
                }
            }
        }

        if (calendar is not null)
        {
            foreach (var taskId in changes.Tasks.Added.Concat(changes.Tasks.Updated.Keys))
            {
                if ((after.Find(taskId)?.CalendarId is { } calendarId) && !calendar.CanHold(calendarId))
                {
                    return BindingRefusal.Id(calendarId, calendar.Name);
                }
            }
        }

        return null;
    }

    BindingRefusal? IBindingSide.CheckTaskId(string taskId) =>
        !id!.CanHold(taskId) ? BindingRefusal.Id(taskId, id.Name) : (parent is not null) && !parent.CanHold(taskId) ? BindingRefusal.Id(taskId, parent.Name) : null;

    BindingRefusal? IBindingSide.CheckResourceId(string resourceId) => null;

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
        foreach (var (item, taskId) in loaded)
        {
            Track(item, taskId);
            var task = snapshot.Find(taskId)!;
            remembered.AddOrUpdate(task, item);
            WriteTask(item, task, snapshot.WorkOf(task));
        }

        loaded = [];
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var taskId in e.DeletedTasks)
        {
            if ((Untrack(taskId) is { } item) && CanChangeItems)
            {
                BindingItems.Remove(list!, item);
            }
        }

        foreach (var task in e.AddedTasks.Select(e.After.Find).OfType<GanttTask>().OrderBy(x => e.After.GetRowNumber(x.Id)))
        {
            if (incoming.Remove(task.Id, out var arrived))
            {
                Track(arrived, task.Id);
                remembered.AddOrUpdate(task, arrived);
                WriteTask(arrived, task, e.After.WorkOf(task));
                continue;
            }

            if (!CanChangeItems)
            {
                continue;
            }

            var item = pending.Remove(task.Id, out var created) ? created : remembered.TryGetValue(task, out var kept) ? kept : BindingItems.New(Create);
            Track(item, task.Id);
            remembered.AddOrUpdate(task, item);
            WriteTask(item, task, e.After.WorkOf(task));
            list!.Insert(InsertPosition(e.After, task), item);
        }

        foreach (var taskId in e.UpdatedTasks)
        {
            if (incoming.Remove(taskId, out var arrived))
            {
                Untrack(taskId);
                Track(arrived, taskId);
            }

            if (items.TryGetValue(taskId, out var item) && !dirty.Contains(item) && (e.After.Find(taskId) is { } task))
            {
                remembered.AddOrUpdate(task, item);
                WriteTask(item, task, e.After.WorkOf(task));
            }
        }

        if ((order is null) && CanChangeItems)
        {
            foreach (var task in e.UpdatedTasks.Where(x => (e.GetTaskChanges(x) & GanttChangeParts.Parent) != 0).Select(e.After.Find).OfType<GanttTask>().OrderBy(x => e.After.GetRowNumber(x.Id)))
            {
                Relocate(e.After, task);
            }
        }

        var (parents, topLevel) = TouchedParents(e);
        if (order is not null)
        {
            foreach (var parentId in parents)
            {
                Renumber(e.After.GetChildren(parentId));
            }

            if (topLevel)
            {
                Renumber(e.After.TopLevel);
            }
        }
        else if (CanChangeItems)
        {
            foreach (var parentId in parents)
            {
                Arrange(e.After, e.After.GetChildren(parentId));
            }

            if (topLevel)
            {
                Arrange(e.After, e.After.TopLevel);
            }
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        if (!items.Remove(change.OldId, out var item))
        {
            return;
        }

        items[change.NewId] = item;
        ids[item] = change.NewId;
        id!.Write(item, change.NewId);
        remembered.AddOrUpdate(after.Find(change.NewId)!, item);
        foreach (var child in after.GetChildren(change.NewId))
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

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
    }

    void IBindingSide.MarkAll() => all = true;

    void IBindingSide.ApplyRenames()
    {
        var renames = new List<(string OldId, string NewId)>();
        IEnumerable<TItem> candidates = all ? ids.Keys : dirty;
        foreach (var item in candidates)
        {
            var known = ids[item];
            var now = id!.Read(item) ?? throw new GanttException($"The task '{known}' has no ID.");
            if (!String.Equals(now, known, StringComparison.Ordinal))
            {
                renames.Add((known, now));
            }
        }

        foreach (var (oldId, newId) in renames)
        {
            hub.Gantt.RenameTask(oldId, newId);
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
        var positions = new Dictionary<TItem, int>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < current.Count; i++)
        {
            if (!positions.TryAdd(current[i], i))
            {
                throw new GanttException($"The item at {i} in the list of the tasks appears more than once.");
            }
        }

        var arrange = new HashSet<string>(StringComparer.Ordinal);
        var topLevel = false;
        void Touch(string? parentId)
        {
            if (parentId is null)
            {
                topLevel = true;
            }
            else
            {
                arrange.Add(parentId);
            }
        }

        if (scan)
        {
            var removed = ids.Where(x => !positions.ContainsKey(x.Key)).Select(static x => x.Value).ToList();
            TakeReplacements(editor, current, removed, changed);
            if (removed.Count > 0)
            {
                editor.DeleteTasks(removed);
                if (!CanChangeItems && ids.Any(x => positions.ContainsKey(x.Key) && (editor.Find(x.Value) is null)))
                {
                    throw new GanttException("The subtasks of a removed task are still in the list.");
                }
            }
        }

        var deferred = new List<TItem>();
        foreach (var item in changed)
        {
            if (!ids.TryGetValue(item, out var taskId) || (editor.Find(taskId) is not { } existing))
            {
                continue;
            }

            var task = ReadTask(item, taskId, existing, x => editor.WorkOf(x, editor.IsGroup(x.Id)));
            if (Waits(editor, task))
            {
                deferred.Add(item);
                continue;
            }

            Update(editor, existing, task, Touch);
        }

        var sequence = new List<string>();
        var arriving = new Dictionary<string, (TItem Item, GanttTask Task)>(StringComparer.Ordinal);
        foreach (var item in scan ? current.Where(x => !ids.ContainsKey(x)) : [])
        {
            var taskId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The task at {positions[item]} in the list has no ID.");
            if ((editor.Find(taskId) is not null) || !arriving.TryAdd(taskId, (item, ReadTask(item, taskId, null, x => editor.WorkOf(x, false)))))
            {
                throw new GanttException($"The task '{taskId}' already exists.");
            }

            sequence.Add(taskId);
        }

        var owners = new HashSet<string>(arriving.Values.Select(static x => x.Task.ParentId).Concat(deferred.Select(x => parent?.Read(x))).OfType<string>(), StringComparer.Ordinal);
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var taskId in sequence)
        {
            var chain = new List<string>();
            for (var cursor = taskId; (cursor is not null) && !done.Contains(cursor) && arriving.ContainsKey(cursor); cursor = arriving[cursor].Task.ParentId)
            {
                if (chain.Contains(cursor, StringComparer.Ordinal))
                {
                    throw new GanttException($"The parents of the task '{cursor}' make a cycle.");
                }

                chain.Add(cursor);
            }

            for (var i = chain.Count - 1; i >= 0; i--)
            {
                var (item, task) = arriving[chain[i]];
                editor.TakeTask(owners.Contains(task.Id) ? AsGroup(task) : task);
                incoming[task.Id] = item;
                done.Add(task.Id);
                Touch(task.ParentId);
            }
        }

        while (deferred.Count > 0)
        {
            var waiting = new List<TItem>();
            foreach (var item in deferred)
            {
                if (!TakeDeferred(editor, item, Touch, false))
                {
                    waiting.Add(item);
                }
            }

            if (waiting.Count == deferred.Count)
            {
                TakeDeferred(editor, waiting[0], Touch, true);
                waiting.RemoveAt(0);
            }

            deferred = waiting;
        }

        if (scan)
        {
            topLevel = true;
            arrange.UnionWith(ids.Values.Concat(incoming.Keys).Where(editor.IsGroup));
        }

        foreach (var parentId in arrange.Where(editor.IsGroup))
        {
            ArrangeModel(editor, parentId, positions);
        }

        if (topLevel)
        {
            ArrangeModel(editor, null, positions);
        }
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

    private static GanttTask AsGroup(GanttTask task)
    {
        var first = task.Start <= task.Finish ? task.Start : task.Finish;
        return task with { Start = first, Finish = first, Progress = 0 };
    }

    private GanttTaskBinding<TItem> Set<TSlot>(out TSlot? slot, TSlot value)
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

    private void Track(TItem item, string taskId)
    {
        items[taskId] = item;
        if (ids.TryAdd(item, taskId))
        {
            if (item is INotifyPropertyChanged notifier)
            {
                notifier.PropertyChanged += OnItemChanged;
            }
        }
        else
        {
            ids[item] = taskId;
        }
    }

    private TItem? Untrack(string taskId)
    {
        if (!items.Remove(taskId, out var item))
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

    private void TakeReplacements(SnapshotEditor editor, IEnumerable<TItem> current, List<string> removed, List<TItem> changed)
    {
        if (removed.Count == 0)
        {
            return;
        }

        var gone = new HashSet<string>(removed, StringComparer.Ordinal);
        foreach (var item in current)
        {
            if (!ids.ContainsKey(item) && (id!.Read(item) is { } taskId) && gone.Remove(taskId))
            {
                Untrack(taskId);
                Track(item, taskId);
                if (editor.Find(taskId) is { } task)
                {
                    remembered.AddOrUpdate(task, item);
                }

                changed.Add(item);
            }
        }

        removed.RemoveAll(x => !gone.Contains(x));
    }

    private static bool Waits(SnapshotEditor editor, GanttTask task) =>
        (task.ParentId is { } parentId) && ((editor.Find(parentId) is null) || editor.IsDescendant(parentId, task.Id));

    private bool TakeDeferred(SnapshotEditor editor, TItem item, Action<string?> touch, bool force)
    {
        var taskId = ids[item];
        var existing = editor.Find(taskId)!;
        var task = ReadTask(item, taskId, existing, x => editor.WorkOf(x, editor.IsGroup(x.Id)));
        if (!force && Waits(editor, task))
        {
            return false;
        }

        Update(editor, existing, task, touch);
        return true;
    }

    private void Update(SnapshotEditor editor, GanttTask existing, GanttTask task, Action<string?> touch)
    {
        editor.ReplaceTask(task);
        if ((order is not null) || !String.Equals(existing.ParentId, task.ParentId, StringComparison.Ordinal))
        {
            touch(task.ParentId);
        }
    }

    private void ArrangeModel(SnapshotEditor editor, string? parentId, Dictionary<TItem, int> positions)
    {
        var children = editor.ChildIds(parentId).ToArray();
        if (children.Length < 2)
        {
            return;
        }

        var desired = children
            .Select((x, i) => (Id: x, Item: items.GetValueOrDefault(x) ?? incoming.GetValueOrDefault(x), Index: i))
            .OrderBy(x => (x.Item is not null) && (order is not null) ? order.Read(x.Item) : 0)
            .ThenBy(x => (x.Item is not null) && positions.TryGetValue(x.Item, out var position) ? position : Int32.MaxValue)
            .ThenBy(static x => x.Index)
            .Select(static x => x.Id)
            .ToArray();
        if (desired.SequenceEqual(children, StringComparer.Ordinal))
        {
            return;
        }

        for (var i = desired.Length - 1; i >= 0; i--)
        {
            editor.MoveTask(desired[i], parentId, i + 1 < desired.Length ? desired[i + 1] : null);
        }
    }

    private GanttTask ReadTask(TItem item, string taskId, GanttTask? existing, Func<GanttTask, WorkCalendar> workOf)
    {
        var task = existing ?? new GanttTask { Id = taskId, Start = default, Finish = default };
        task = task with
        {
            Id = taskId,
            CalendarId = calendar is null ? task.CalendarId : calendar.Read(item),
            IgnoreResourceCalendars = ignoreResourceCalendars?.Read(item) ?? task.IgnoreResourceCalendars
        };
        var work = workOf(task);
        var taskKind = kind?.Read(item) ?? task.Kind;
        var milestone = taskKind == GanttTaskKind.Milestone;
        var held = existing?.Kind == taskKind ? existing : null;
        return task with
        {
            Name = name is null ? task.Name : name.Read(item) ?? string.Empty,
            Kind = taskKind,
            Start = BoundDates.Resolve(work, start!.Read(item), Dated(BoundDateParts.Start), milestone, held?.Start, milestone ? DateTime.MinValue : null),
            Finish = BoundDates.Resolve(work, finish!.Read(item), Dated(BoundDateParts.Finish), true, held?.Finish, milestone ? DateTime.MinValue : held?.Start),
            Deadline = deadline is null ? task.Deadline : BoundDates.Resolve(work, deadline.Read(item), Dated(BoundDateParts.Deadline), true, existing?.Deadline, DateTime.MinValue),
            Progress = progress?.Read(item) ?? task.Progress,
            Mode = mode?.Read(item) ?? task.Mode,
            Constraint = constraintType is null ? task.Constraint : ReadConstraint(item, work, milestone, held?.Constraint),
            ParentId = parent is null ? task.ParentId : parent.Read(item),
            Notes = notes is null ? task.Notes : notes.Read(item),
            Color = color is null ? task.Color : color.Read(item)
        };
    }

    private void WriteTask(TItem item, GanttTask task, WorkCalendar work)
    {
        var milestone = task.Kind == GanttTaskKind.Milestone;
        id!.Write(item, task.Id);
        name?.Write(item, task.Name);
        kind?.Write(item, task.Kind);
        start!.Write(item, Dated(BoundDateParts.Start) ? BoundDates.DateOf(task.Start, milestone ? DateTime.MinValue : null) : task.Start);
        finish!.Write(item, Dated(BoundDateParts.Finish) ? BoundDates.DateOf(task.Finish, milestone ? DateTime.MinValue : task.Start) : task.Finish);
        deadline?.Write(item, Dated(BoundDateParts.Deadline) && (task.Deadline is { } due) ? BoundDates.DateOf(due, DateTime.MinValue) : task.Deadline);
        progress?.Write(item, task.Progress);
        mode?.Write(item, task.Mode);
        if ((constraintType is not null) && (ReadConstraint(item, work, milestone, task.Constraint) != task.Constraint))
        {
            constraintType.Write(item, task.Constraint?.Type);
            constraintDate!.Write(
                item,
                Dated(BoundDateParts.Constraint) && (task.Constraint is { } constraint)
                    ? BoundDates.DateOf(constraint.Date, milestone || (ConstraintRules.EndOf(constraint.Type) == GanttTaskEnd.Finish) ? DateTime.MinValue : null)
                    : task.Constraint?.Date);
        }

        parent?.Write(item, task.ParentId);
        notes?.Write(item, task.Notes);
        color?.Write(item, task.Color);
        calendar?.Write(item, task.CalendarId);
        ignoreResourceCalendars?.Write(item, task.IgnoreResourceCalendars);
    }

    private GanttConstraint? ReadConstraint(TItem item, WorkCalendar work, bool milestone, GanttConstraint? current) =>
        (constraintType!.Read(item) is { } type) && (constraintDate!.Read(item) is { } date)
            ? new GanttConstraint(
                type,
                BoundDates.Resolve(
                    work,
                    date,
                    Dated(BoundDateParts.Constraint),
                    ConstraintRules.AtFinish(type, milestone),
                    (current is { } held) && (held.Type == type) ? held.Date : null,
                    milestone || (ConstraintRules.EndOf(type) == GanttTaskEnd.Finish) ? DateTime.MinValue : null))
            : null;

    private bool Dated(BoundDateParts part) => (dateParts & part) != BoundDateParts.None;

    private GanttTaskBinding<TItem> Set<TSlot>(out TSlot? field, TSlot value, BoundDateParts part, bool dated)
        where TSlot : class
    {
        dateParts = dated ? dateParts | part : dateParts & ~part;
        return Set(out field, value);
    }

    private (HashSet<string> Parents, bool TopLevel) TouchedParents(GanttChangedEventArgs e)
    {
        var parents = new HashSet<string>(StringComparer.Ordinal);
        var topLevel = false;
        void Touch(string? parentId, GanttSnapshot snapshot)
        {
            if (parentId is null)
            {
                topLevel = true;
            }
            else if (snapshot.Contains(parentId))
            {
                parents.Add(parentId);
            }
        }

        foreach (var taskId in e.AddedTasks)
        {
            Touch(e.After.Find(taskId)?.ParentId, e.After);
        }

        foreach (var taskId in order is not null ? e.DeletedTasks : [])
        {
            Touch(e.Before.Find(taskId)?.ParentId, e.After);
        }

        foreach (var taskId in e.UpdatedTasks)
        {
            if ((e.GetTaskChanges(taskId) & (GanttChangeParts.Parent | GanttChangeParts.Order)) != 0)
            {
                Touch(e.Before.Find(taskId)?.ParentId, e.After);
                Touch(e.After.Find(taskId)?.ParentId, e.After);
            }
        }

        return (parents, topLevel);
    }

    private void Renumber(IReadOnlyList<GanttTask> siblings)
    {
        for (var i = 0; i < siblings.Count; i++)
        {
            if (items.TryGetValue(siblings[i].Id, out var item) && !dirty.Contains(item))
            {
                order!.Write(item, i);
            }
        }
    }

    private void Arrange(GanttSnapshot snapshot, IEnumerable<GanttTask> siblings)
    {
        var previous = -1;
        string? previousId = null;
        foreach (var sibling in siblings)
        {
            if (!items.TryGetValue(sibling.Id, out var item))
            {
                continue;
            }

            var position = BindingItems.IndexOf(list!, item);
            if ((previousId is not null) && (position < previous))
            {
                var block = BlockOf(snapshot, position, sibling.Id);
                var moved = new List<TItem>(block);
                for (var i = 0; i < block; i++)
                {
                    moved.Add(list![position]);
                    list.RemoveAt(position);
                }

                var at = EndOf(snapshot, BindingItems.IndexOf(list!, items[previousId]), previousId) + 1;
                for (var i = 0; i < moved.Count; i++)
                {
                    list!.Insert(at + i, moved[i]);
                }

                position = at;
            }

            previous = position;
            previousId = sibling.Id;
        }
    }

    private void Relocate(GanttSnapshot snapshot, GanttTask task)
    {
        if (!items.TryGetValue(task.Id, out var item) || (BindingItems.IndexOf(list!, item) is not (var position and >= 0)))
        {
            return;
        }

        var block = BlockOf(snapshot, position, task.Id);
        var moved = new List<TItem>(block);
        for (var i = 0; i < block; i++)
        {
            moved.Add(list![position]);
            list.RemoveAt(position);
        }

        var at = InsertPosition(snapshot, task);
        for (var i = 0; i < moved.Count; i++)
        {
            list!.Insert(at + i, moved[i]);
        }
    }

    private int InsertPosition(GanttSnapshot snapshot, GanttTask task)
    {
        var siblings = task.ParentId is { } parentId ? snapshot.GetChildren(parentId) : snapshot.TopLevel;
        var at = 0;
        while ((at < siblings.Length) && !String.Equals(siblings[at].Id, task.Id, StringComparison.Ordinal))
        {
            at++;
        }

        for (var i = at - 1; i >= 0; i--)
        {
            if (items.TryGetValue(siblings[i].Id, out var previous))
            {
                var position = BindingItems.IndexOf(list!, previous);
                if (position >= 0)
                {
                    return EndOf(snapshot, position, siblings[i].Id) + 1;
                }
            }
        }

        var next = -1;
        for (var i = at + 1; (i < siblings.Length) && (next < 0); i++)
        {
            next = items.TryGetValue(siblings[i].Id, out var item) ? BindingItems.IndexOf(list!, item) : -1;
        }

        var under = (task.ParentId is { } owner) && items.TryGetValue(owner, out var parentItem) ? BindingItems.IndexOf(list!, parentItem) : -1;
        if (under >= 0)
        {
            return next >= 0 ? Math.Min(under + 1, next) : under + 1;
        }

        return next >= 0 ? next : list!.Count;
    }

    private int BlockOf(GanttSnapshot snapshot, int position, string taskId) => EndOf(snapshot, position, taskId) - position + 1;

    private int EndOf(GanttSnapshot snapshot, int position, string taskId)
    {
        var end = position;
        while ((end + 1 < list!.Count) && ids.TryGetValue(list[end + 1], out var next) && IsDescendant(snapshot, next, taskId))
        {
            end++;
        }

        return end;
    }

    private static bool IsDescendant(GanttSnapshot snapshot, string taskId, string ancestorId)
    {
        var current = snapshot.Find(taskId)?.ParentId;
        while (current is not null)
        {
            if (String.Equals(current, ancestorId, StringComparison.Ordinal))
            {
                return true;
            }

            current = snapshot.Find(current)?.ParentId;
        }

        return false;
    }
}
