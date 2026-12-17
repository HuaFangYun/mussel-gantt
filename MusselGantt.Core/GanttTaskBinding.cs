namespace MusselGantt;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

using MusselGantt.Internal;

public sealed class GanttTaskBinding<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : ITaskSide
    where TItem : class
{
    private readonly BindingHub hub;

    private readonly BoundItems<TItem, string> bound;

    private readonly Dictionary<string, TItem> items = new(StringComparer.Ordinal);

    private readonly Dictionary<string, TItem> pending = new(StringComparer.Ordinal);

    private readonly Dictionary<string, (TItem Item, int Index)> incoming = new(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<GanttTask, TItem> remembered = [];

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
        bound = new BoundItems<TItem, string>(hub, listName, "tasks", source);
    }

    public Func<TItem>? Create { get; set; }

    IBoundItems IBindingSide.Items => bound;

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
        string?[] names = [id.Name, name?.Name, kind?.Name, start.Name, finish.Name, deadline?.Name, progress?.Name, mode?.Name, constraintType?.Name, constraintDate?.Name, parent?.Name, order?.Name, notes?.Name, color?.Name, calendar?.Name, ignoreResourceCalendars?.Name];
        bound.Names.UnionWith(names.OfType<string>());
    }

    List<GanttTask> ITaskSide.Read(GanttSnapshot current)
    {
        var next = bound.Source;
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

        bound.Load(next, read);
        return result;
    }

    string ITaskSide.NewId()
    {
        if (!bound.CanChange)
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

        if (items.ContainsKey(taskId) || pending.ContainsKey(taskId) || (hub.Gantt.Find(taskId) is not null))
        {
            throw new GanttException($"The task '{taskId}' already exists.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
        }

        pending[taskId] = item;
        return taskId;
    }

    BindingRefusal? IBindingSide.Check(IElementReader before, IElementReader after, ChangeSet changes)
    {
        if (((changes.Tasks.Added.Count > 0) || (changes.Tasks.Deleted.Count > 0)) && !bound.CanChange)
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
        items.Clear();
        pending.Clear();
        incoming.Clear();
        foreach (var (item, taskId) in bound.Bind())
        {
            items.Add(taskId, item);
            var task = snapshot.Find(taskId)!;
            WriteTask(item, task, snapshot.WorkOf(task));
        }
    }

    void IBindingSide.Write(GanttChangedEventArgs e)
    {
        foreach (var taskId in e.DeletedTasks)
        {
            Leave(e.Before, taskId);
        }

        var places = bound.CanChange ? new TaskPlaces<TItem>(e.After, bound, items, order is null ? e.AddedTasks.Concat(e.UpdatedTasks.Where(x => IsMoved(e, x))) : e.AddedTasks) : null;
        foreach (var task in InOrder(e.After, e.AddedTasks))
        {
            if (Arrive(task.Id))
            {
                WriteTask(items[task.Id], task, e.After.WorkOf(task));
            }
            else if (places is not null)
            {
                var item = pending.Remove(task.Id, out var created) ? created : remembered.TryGetValue(task, out var kept) && !bound.Contains(kept) ? kept : BindingItems.New(Create);
                items[task.Id] = item;
                bound.Track(item, task.Id);
                WriteTask(item, task, e.After.WorkOf(task));
                places.Insert(task, item);
            }
        }

        foreach (var taskId in e.UpdatedTasks)
        {
            if (incoming.ContainsKey(taskId))
            {
                Leave(e.Before, taskId);
                Arrive(taskId);
            }

            if (items.TryGetValue(taskId, out var item) && (e.After.Find(taskId) is { } task))
            {
                remembered.AddOrUpdate(e.Before.Find(taskId)!, item);
                if (!bound.IsWaiting(item))
                {
                    WriteTask(item, task, e.After.WorkOf(task));
                }
            }
        }

        if (order is not null)
        {
            foreach (var siblings in TouchedSiblings(e))
            {
                Renumber(siblings);
            }
        }
        else
        {
            places?.Arrange(x => (e.GetTaskChanges(x) & GanttChangeParts.Parent) != 0);
        }
    }

    void IBindingSide.RenameTask(GanttIdChange change, GanttSnapshot after)
    {
        if (!items.Remove(change.OldId, out var item))
        {
            return;
        }

        items[change.NewId] = item;
        bound.Track(item, change.NewId);
        id!.Write(item, change.NewId);
        foreach (var child in parent is not null ? after.GetChildren(change.NewId) : [])
        {
            if (items.TryGetValue(child.Id, out var childItem) && String.Equals(parent!.Read(childItem), change.OldId, StringComparison.Ordinal))
            {
                parent.Write(childItem, change.NewId);
            }
        }
    }

    void IBindingSide.RenameResource(GanttIdChange change, GanttSnapshot after)
    {
    }

    void IBindingSide.ApplyRenames()
    {
        var renames = new List<(string OldId, string NewId)>();
        foreach (var item in bound.Waiting)
        {
            var known = bound.KeyOf(item);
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
        if (bound.Take() is not { } taken)
        {
            return;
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

        var removed = bound.TakeReplacements(taken, items, id!.Read);
        if (removed.Count > 0)
        {
            taken.Moved.AddRange(MoveOut(editor, taken.Changed, removed));
            editor.DeleteTasks(removed);
            if (!bound.CanChange && editor.Changes.Tasks.Deleted.Exists(x => items.TryGetValue(x, out var item) && (bound.IndexOf(item) >= 0)))
            {
                throw new GanttException("The subtasks of a removed task are still in the list.");
            }
        }

        var deferred = new List<TItem>();
        foreach (var item in taken.Changed)
        {
            var taskId = bound.KeyOf(item);
            if (editor.Find(taskId) is not { } existing)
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
        var arriving = new Dictionary<string, (TItem Item, int Index, GanttTask Task)>(StringComparer.Ordinal);
        foreach (var (item, index) in taken.Arrived)
        {
            var taskId = id!.Read(item) ?? id.Create() ?? throw new GanttException($"The task at {index} in the list has no ID.");
            if ((editor.Find(taskId) is not null) || !arriving.TryAdd(taskId, (item, index, ReadTask(item, taskId, null, x => editor.WorkOf(x, false)))))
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
                var (item, index, task) = arriving[chain[i]];
                editor.TakeTask(owners.Contains(task.Id) ? AsGroup(task) : task);
                incoming[task.Id] = (item, index);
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

        foreach (var item in taken.Moved)
        {
            if (editor.Find(bound.KeyOf(item)) is { } task)
            {
                Touch(task.ParentId);
            }
        }

        foreach (var parentId in arrange.Where(editor.IsGroup))
        {
            ArrangeModel(editor, parentId);
        }

        if (topLevel)
        {
            ArrangeModel(editor, null);
        }
    }

    void IBindingSide.EndApply(bool applied) => incoming.Clear();

    void IBindingSide.Detach()
    {
        bound.Detach();
        items.Clear();
        pending.Clear();
        incoming.Clear();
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

    private static bool IsMoved(GanttChangedEventArgs e, string taskId) => (e.GetTaskChanges(taskId) & (GanttChangeParts.Parent | GanttChangeParts.Order)) != 0;

    private static IEnumerable<GanttTask> InOrder(GanttSnapshot snapshot, IEnumerable<string> taskIds) =>
        taskIds.Select(snapshot.Find).OfType<GanttTask>().OrderBy(x => snapshot.RowOf(x.Id));

    private void Leave(GanttSnapshot before, string taskId)
    {
        if (items.Remove(taskId, out var item))
        {
            remembered.AddOrUpdate(before.Find(taskId)!, item);
            bound.Remove(item);
        }
    }

    private bool Arrive(string taskId)
    {
        if (!incoming.Remove(taskId, out var arrived))
        {
            return false;
        }

        items[taskId] = arrived.Item;
        bound.Track(arrived.Item, taskId, arrived.Index);
        return true;
    }

    private List<TItem> MoveOut(SnapshotEditor editor, List<TItem> changed, IEnumerable<string> removed)
    {
        var gone = new HashSet<string>(removed, StringComparer.Ordinal);
        var result = new List<TItem>();
        foreach (var item in parent is not null ? changed : [])
        {
            var taskId = bound.KeyOf(item);
            if ((editor.Find(taskId)?.ParentId is { } parentId) && !String.Equals(parent!.Read(item), parentId, StringComparison.Ordinal) && IsUnder(editor, parentId, gone))
            {
                editor.MoveTask(taskId, null, null);
                result.Add(item);
            }
        }

        return result;
    }

    private static bool IsUnder(SnapshotEditor editor, string taskId, HashSet<string> gone)
    {
        for (var current = taskId; current is not null; current = editor.Find(current)?.ParentId)
        {
            if (gone.Contains(current))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Waits(SnapshotEditor editor, GanttTask task) =>
        (task.ParentId is { } parentId) && ((editor.Find(parentId) is null) || editor.IsDescendant(parentId, task.Id));

    private bool TakeDeferred(SnapshotEditor editor, TItem item, Action<string?> touch, bool force)
    {
        var taskId = bound.KeyOf(item);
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

    private void ArrangeModel(SnapshotEditor editor, string? parentId)
    {
        var children = editor.ChildIds(parentId).ToArray();
        var places = children.Select(PlaceOf).ToArray();
        if (places.Zip(places.Skip(1), static (x, y) => x.CompareTo(y)).All(static x => x < 0))
        {
            return;
        }

        Array.Sort(places, children);
        var kept = BindingItems.LongestIncreasing([.. places.Select(static x => x.Current)]);
        for (var i = children.Length - 1; i >= 0; i--)
        {
            if (!kept[i])
            {
                editor.MoveTask(children[i], parentId, i + 1 < children.Length ? children[i + 1] : null);
            }
        }
    }

    private (int Order, int Index, int Current) PlaceOf(string taskId, int current)
    {
        var (item, index) = incoming.TryGetValue(taskId, out var arrived) ? arrived : items.TryGetValue(taskId, out var known) ? (known, bound.IndexOf(known)) : (null, -1);
        return ((item is not null) && (order is not null) ? order.Read(item) : 0, index < 0 ? Int32.MaxValue : index, current);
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

    private static List<ImmutableArray<GanttTask>> TouchedSiblings(GanttChangedEventArgs e)
    {
        var parents = new HashSet<string>(StringComparer.Ordinal);
        var topLevel = false;
        void Touch(GanttSnapshot snapshot, string taskId)
        {
            if (snapshot.Find(taskId) is not { } task)
            {
                return;
            }

            if (task.ParentId is null)
            {
                topLevel = true;
            }
            else if (e.After.Contains(task.ParentId))
            {
                parents.Add(task.ParentId);
            }
        }

        foreach (var taskId in e.AddedTasks)
        {
            Touch(e.After, taskId);
        }

        foreach (var taskId in e.DeletedTasks)
        {
            Touch(e.Before, taskId);
        }

        foreach (var taskId in e.UpdatedTasks)
        {
            if (IsMoved(e, taskId))
            {
                Touch(e.Before, taskId);
                Touch(e.After, taskId);
            }
        }

        var result = parents.Select(e.After.GetChildren).ToList();
        if (topLevel)
        {
            result.Add(e.After.TopLevel);
        }

        return result;
    }

    private void Renumber(ImmutableArray<GanttTask> siblings)
    {
        for (var i = 0; i < siblings.Length; i++)
        {
            if (items.TryGetValue(siblings[i].Id, out var item) && !bound.IsWaiting(item))
            {
                order!.Write(item, i);
            }
        }
    }
}
