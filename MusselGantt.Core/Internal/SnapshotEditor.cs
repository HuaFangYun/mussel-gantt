namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

internal sealed class SnapshotEditor : IElementReader
{
    private const GanttChangeParts PushParts =
        GanttChangeParts.Dates | GanttChangeParts.Progress | GanttChangeParts.Mode | GanttChangeParts.Kind | GanttChangeParts.Parent | GanttChangeParts.Constraint | GanttChangeParts.Calendar;

    private readonly SnapshotDraft draft;

    private readonly HashSet<int> pushFrom = [];

    private readonly HashSet<int> regroup = [];

    private readonly HashSet<int> pushed = [];

    private readonly Dictionary<int, (GanttTask Original, GanttTask Written)> written = [];

    private readonly HashSet<int> compacted = [];

    private readonly HashSet<int> taken = [];

    private readonly JsonTypeInfo? dataType;

    private bool pushAll;

    public SnapshotEditor(GanttSnapshot source, JsonTypeInfo? dataType)
        : this(new SnapshotDraft(source), dataType)
    {
    }

    public SnapshotEditor(SnapshotDraft draft, JsonTypeInfo? dataType)
    {
        this.draft = draft;
        this.dataType = dataType;
    }

    public ChangeSet Changes { get; } = new();

    public bool Patching { get; init; }

    public WorkCalendar Work => Calendars.ProjectWork;

    public CalendarIndex Calendars => draft.Calendars;

    private TaskTable Tasks => draft.Tasks;

    public static bool IsFinishBound(GanttDependencyType type) => type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish;

    public WorkCalendar WorkOf(GanttTask task, bool group) => Calendars.WorkOf(task, group, draft.Resources.ById);

    public GanttTask? Find(string id) => draft.Find(id);

    public bool HasResource(string id) => draft.Resources.Contains(id);

    public GanttResource? FindResource(string id) => draft.FindResource(id);

    public GanttDependency? FindDependency(GanttDependencyKey key) => Tasks.LinkOf(key)?.Dependency;

    public bool IsGroup(string id) => Tasks.Find(id) is { IsGroup: true };

    public IReadOnlyList<string> ChildIds(string? parentId)
    {
        var parent = parentId is null ? TaskTable.Root : Tasks.SlotOf(parentId);
        return parent < 0 ? [] : [.. Tasks[parent].Children.Items.ToArray().Select(IdOf)];
    }

    public void AddTask(GanttTask task, string? beforeId)
    {
        task = Normalize(task);
        if (String.IsNullOrEmpty(task.Id))
        {
            throw new GanttException("The ID of a task is empty.");
        }

        if (Find(task.Id) is not null)
        {
            throw new GanttException($"The task '{task.Id}' already exists.");
        }

        var parent = TaskTable.Root;
        if (task.ParentId is { } parentId)
        {
            parent = Require(parentId);
            if (Tasks[parent].Task.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }

            if (FinishBound(parent) is not null)
            {
                throw GroupSuccessor(parentId);
            }
        }

        CheckTask(task, false);
        var index = beforeId is null ? Tasks[parent].Children.Count : IndexIn(parent, beforeId);
        if (index < 0)
        {
            throw new GanttException($"The task '{beforeId}' is not a sibling of the new task.");
        }

        pushFrom.Add(draft.Add(task, parent, index));
        Changes.Tasks.MarkAdded(task.Id);
        Changes.Targets.Add(task.Id);
    }

    public void TakeTask(GanttTask task)
    {
        AddTask(task, null);
        taken.Add(Tasks.SlotOf(task.Id));
    }

    public void ReplaceTask(GanttTask task)
    {
        task = Normalize(task);
        var slot = Require(task.Id);
        var original = Tasks[slot].Task;
        var group = Tasks[slot].IsGroup;
        if (group && ((task.Start != original.Start) || (task.Finish != original.Finish) || (task.Progress != original.Progress)))
        {
            throw GroupValues(task.Id);
        }

        if (group && (task.Kind == GanttTaskKind.Milestone))
        {
            throw MilestoneParent(task.Id);
        }

        if (group && (task.Constraint is not null) && (task.Constraint != original.Constraint))
        {
            throw GroupConstraint(task.Id);
        }

        if (group && (((task.CalendarId is not null) && !String.Equals(task.CalendarId, original.CalendarId, StringComparison.Ordinal)) || (task.IgnoreResourceCalendars && !original.IgnoreResourceCalendars)))
        {
            throw new GanttException($"The group '{task.Id}' cannot take a calendar.");
        }

        CheckTask(task, group);
        var moved = !String.Equals(task.ParentId, original.ParentId, StringComparison.Ordinal) && Relocate(task.Id, task.ParentId, null);
        var parts = SnapshotContent.PartsOf(original, task) | (moved ? GanttChangeParts.Order : GanttChangeParts.None);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        if (!group && ((parts & GanttChangeParts.Dates) != GanttChangeParts.None))
        {
            Remember(slot, original, task);
        }

        var before = WorkOf(original, group);
        draft.Write(slot, task, parts);
        Changes.Tasks.MarkUpdated(task.Id, parts);
        Changes.Targets.Add(task.Id);
        if ((parts & PushParts) != GanttChangeParts.None)
        {
            pushFrom.Add(slot);
        }

        if (((parts & (GanttChangeParts.Calendar | GanttChangeParts.Assignments)) != GanttChangeParts.None) && ((parts & GanttChangeParts.Dates) == GanttChangeParts.None) && !taken.Contains(slot))
        {
            Recount(slot, before);
        }
    }

    public void RestoreTask(GanttTask task)
    {
        var slot = Require(task.Id);
        if (ReferenceEquals(Tasks[slot].Task, task))
        {
            return;
        }

        CheckTask(task, Tasks[slot].IsGroup);
        var parts = SnapshotContent.PartsOf(Tasks[slot].Task, task);
        draft.Write(slot, task, parts);
        if (parts != GanttChangeParts.None)
        {
            Changes.Tasks.MarkUpdated(task.Id, parts);
            (Tasks[slot].IsGroup ? regroup : pushFrom).Add(slot);
        }
    }

    public void DeleteTasks(IEnumerable<string> ids)
    {
        var removed = new HashSet<int>();
        var order = new List<int>();
        foreach (var id in ids)
        {
            var slot = Require(id);
            Changes.Targets.Add(id);
            if (removed.Add(slot))
            {
                order.Add(slot);
                order.AddRange(DescendantsOf(slot).Where(removed.Add));
            }
        }

        var links = new HashSet<GanttLink>();
        foreach (var slot in order)
        {
            Changes.Tasks.MarkDeleted(IdOf(slot));
            links.UnionWith(Tasks[slot].Incoming.Items.ToArray());
            links.UnionWith(Tasks[slot].Outgoing.Items.ToArray());
        }

        foreach (var link in links.OrderBy(static x => x.Order))
        {
            draft.RemoveLink(link);
            Changes.Dependencies.MarkDeleted(link.Dependency.Key);
            if (!removed.Contains(link.To))
            {
                pushFrom.Add(link.To);
            }
        }

        foreach (var slot in order)
        {
            if ((Tasks.At(slot) is not { Parent: var parent }) || removed.Contains(parent))
            {
                continue;
            }

            draft.Remove(slot);
            regroup.Add(parent);
        }
    }

    public void MoveTask(string id, string? parentId, string? beforeId)
    {
        var original = Tasks[Require(id)].Task;
        if (!Relocate(id, parentId, beforeId))
        {
            return;
        }

        var parentChanged = !String.Equals(original.ParentId, parentId, StringComparison.Ordinal);
        Changes.Tasks.MarkUpdated(id, parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
        Changes.Targets.Add(id);
    }

    public void MoveTasks(IReadOnlyList<string> ids, string? parentId, string? beforeId) => MoveTasks(ids.Select(x => (x, parentId, beforeId)));

    public void MoveTasks(IEnumerable<(string Id, string? ParentId, string? BeforeId)> moves)
    {
        var saved = draft.Save();
        var moved = new List<(int Slot, int OldParent)>();
        try
        {
            foreach (var (id, parentId, beforeId) in moves)
            {
                var slot = Require(id);
                var oldParent = Tasks[slot].Parent;
                if (Relocate(id, parentId, beforeId, false))
                {
                    moved.Add((slot, oldParent));
                }
            }

            CheckMoved([.. moved.Where(x => Tasks[x.Slot].Parent != x.OldParent).Select(static x => x.Slot)]);
        }
        catch (GanttException)
        {
            draft.Restore(saved);
            throw;
        }

        foreach (var (slot, oldParent) in moved)
        {
            var parentChanged = Tasks[slot].Parent != oldParent;
            if (parentChanged)
            {
                MarkParentChange(slot, oldParent);
            }

            Changes.Tasks.MarkUpdated(IdOf(slot), parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
            Changes.Targets.Add(IdOf(slot));
        }
    }

    public void Indent(string id)
    {
        var slot = Require(id);
        var siblings = Tasks[Tasks[slot].Parent].Children;
        var index = siblings.Items.IndexOf(slot);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' has no sibling above it.");
        }

        MoveTask(id, IdOf(siblings[index - 1]), null);
    }

    public void Outdent(string id)
    {
        var slot = Require(id);
        var parent = Tasks[slot].Parent;
        if (parent == TaskTable.Root)
        {
            throw new GanttException($"The task '{id}' is at the top level.");
        }

        var siblings = Tasks[parent].Children.Items;
        var outer = Tasks[Tasks[parent].Parent].Children;
        var next = outer.Items.IndexOf(parent) + 1;
        var moves = new List<(string Id, string? ParentId, string? BeforeId)> { (id, Tasks[parent].Task.ParentId, next < outer.Count ? IdOf(outer[next]) : null) };
        foreach (var following in siblings[(siblings.IndexOf(slot) + 1)..])
        {
            moves.Add((IdOf(following), id, null));
        }

        MoveTasks(moves);
    }

    public void MoveUp(string id)
    {
        var slot = Require(id);
        var siblings = Tasks[Tasks[slot].Parent].Children;
        var index = siblings.Items.IndexOf(slot);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' is the first of its siblings.");
        }

        MoveTask(id, Tasks[slot].Task.ParentId, IdOf(siblings[index - 1]));
    }

    public void MoveDown(string id)
    {
        var slot = Require(id);
        var siblings = Tasks[Tasks[slot].Parent].Children;
        var index = siblings.Items.IndexOf(slot);
        if (index >= siblings.Count - 1)
        {
            throw new GanttException($"The task '{id}' is the last of its siblings.");
        }

        MoveTask(id, Tasks[slot].Task.ParentId, index + 2 < siblings.Count ? IdOf(siblings[index + 2]) : null);
    }

    public void SetStart(string id, DateTime start)
    {
        var task = RequireLeaf(id);
        var (newStart, finish) = ScheduleRules.MoveTo(WorkOf(task), task, start);
        WriteTask(task, task with { Start = newStart, Finish = finish });
    }

    public void SetFinish(string id, DateTime finish)
    {
        var task = RequireLeaf(id);
        if (task.Kind == GanttTaskKind.Milestone)
        {
            WriteTask(task, task with { Start = finish, Finish = finish });
            return;
        }

        if (finish < task.Start)
        {
            throw FinishBeforeStart(id);
        }

        WriteTask(task, task with { Finish = finish });
    }

    public void SetDuration(string id, double duration)
    {
        if (!(duration >= 0) || (duration > Dates.MaxDuration))
        {
            throw new GanttException($"The duration {duration} is out of the range from 0 to {Dates.MaxDuration}.");
        }

        var task = RequireLeaf(id);
        var start = StartOf(task);
        WriteTask(
            task,
            duration == 0
                ? task with { Kind = GanttTaskKind.Milestone, Finish = task.Start }
                : task with { Kind = GanttTaskKind.Task, Start = start, Finish = ScheduleRules.FinishFrom(WorkOf(task), start, duration) });
    }

    public void SetWorkingTime(string id, TimeSpan time)
    {
        if ((time < TimeSpan.Zero) || (time > TimeSpan.FromDays(Dates.MaxDuration)))
        {
            throw new GanttException($"The working time {time} is out of the range from 0 to {Dates.MaxDuration} days.");
        }

        var task = RequireLeaf(id);
        var start = StartOf(task);
        WriteTask(
            task,
            time == TimeSpan.Zero
                ? task with { Kind = GanttTaskKind.Milestone, Finish = task.Start }
                : task with { Kind = GanttTaskKind.Task, Start = start, Finish = WorkOf(task).AddTime(start, time.Ticks, TimeSide.Finish) });
    }

    public void SetDates(string id, DateTime start, DateTime finish)
    {
        var task = RequireLeaf(id);
        WriteTask(task, task with { Start = start, Finish = finish });
    }

    public void Shift(string id, double days) =>
        Shift(id, (work, leaf) => work.AddDays(leaf.Start, days, ScheduleRules.SideOf(GanttTaskEnd.Start, leaf.Kind == GanttTaskKind.Milestone)), days == 0);

    public void Shift(string id, TimeSpan time) =>
        Shift(id, (work, leaf) => work.AddTime(leaf.Start, time.Ticks, ScheduleRules.SideOf(GanttTaskEnd.Start, leaf.Kind == GanttTaskKind.Milestone)), time == TimeSpan.Zero);

    public void SetProgress(string id, int progress)
    {
        var task = RequireLeaf(id);
        WriteTask(task, task with { Progress = progress });
    }

    public void AddDependency(GanttDependency dependency, long? order = null)
    {
        CheckDependency(dependency);
        var key = dependency.Key;
        if ((FindDependency(key) is not null) || (FindDependency(new GanttDependencyKey(key.SuccessorId, key.PredecessorId)) is not null))
        {
            throw new GanttException($"A dependency between '{key.PredecessorId}' and '{key.SuccessorId}' already exists.");
        }

        if (!draft.AddLink(dependency, order))
        {
            throw Cycle();
        }

        MarkAdded(dependency);
    }

    public CycleGuard CreateCycleGuard(IEnumerable<GanttDependency> candidates) => new(Tasks, candidates);

    public void AddCheckedDependency(GanttDependency dependency)
    {
        draft.AddCheckedLink(dependency);
        MarkAdded(dependency);
    }

    public void RemoveDependency(GanttDependencyKey key)
    {
        var link = Tasks.LinkOf(key) ?? throw MissingDependency(key);
        draft.RemoveLink(link);
        Changes.Dependencies.MarkDeleted(key);
        pushFrom.Add(link.To);
    }

    public void ReplaceDependency(GanttDependency dependency)
    {
        var link = Tasks.LinkOf(dependency.Key) ?? throw MissingDependency(dependency.Key);
        CheckDependency(dependency);
        var parts = SnapshotContent.PartsOf(link.Dependency, dependency);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        draft.ReplaceLink(link, dependency);
        Changes.Dependencies.MarkUpdated(dependency.Key, parts);
        pushFrom.Add(link.To);
    }

    public void SetPredecessors(string successorId, IEnumerable<GanttDependency> items)
    {
        var slot = Require(successorId);
        var list = items.ToArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dependency in list)
        {
            if (!String.Equals(dependency.SuccessorId, successorId, StringComparison.Ordinal))
            {
                throw new GanttException($"The dependency from '{dependency.PredecessorId}' does not lead to the task '{successorId}'.");
            }

            if (!seen.Add(dependency.PredecessorId))
            {
                throw new GanttException($"The predecessor '{dependency.PredecessorId}' is given more than once.");
            }
        }

        foreach (var link in Tasks[slot].Incoming.Items.ToArray())
        {
            if (!seen.Contains(link.Dependency.PredecessorId))
            {
                RemoveDependency(link.Dependency.Key);
            }
        }

        foreach (var dependency in list)
        {
            if (FindDependency(dependency.Key) is not null)
            {
                ReplaceDependency(dependency);
            }
            else
            {
                AddDependency(dependency);
            }
        }
    }

    public void AddResource(GanttResource resource, string? beforeId)
    {
        if (String.IsNullOrEmpty(resource.Id))
        {
            throw new GanttException("The ID of a resource is empty.");
        }

        if (HasResource(resource.Id))
        {
            throw new GanttException($"The resource '{resource.Id}' already exists.");
        }

        CheckResource(resource);
        CheckParents([resource]);
        var position = beforeId is null ? draft.Resources.Count : draft.Resources.PositionOf(beforeId);
        if (position < 0)
        {
            throw new GanttException($"The resource '{beforeId}' does not exist.");
        }

        draft.EditResources().Insert(position, resource);
        Changes.Resources.MarkAdded(resource.Id);
    }

    public void MoveResource(string id, string? beforeId)
    {
        draft.EditResources().Move(id, beforeId);
        Changes.Resources.MarkUpdated(id, GanttChangeParts.Order);
    }

    public void DeleteResources(IEnumerable<string> ids)
    {
        var removed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            removed.Add(HasResource(id) ? id : throw MissingResource(id));
        }

        if (removed.Count == 0)
        {
            return;
        }

        foreach (var id in removed)
        {
            Changes.Resources.MarkDeleted(id);
        }

        var affected = AssignedTo(removed.Contains);
        var table = draft.EditResources();
        foreach (var child in table.Items.Where(x => !removed.Contains(x.Id) && (x.ParentId is { } parentId) && removed.Contains(parentId)))
        {
            var parentId = child.ParentId;
            while ((parentId is not null) && removed.Contains(parentId))
            {
                parentId = table.Find(parentId)!.ParentId;
            }

            table.Replace(child with { ParentId = parentId });
            Changes.Resources.MarkUpdated(child.Id, GanttChangeParts.Parent);
        }

        table.Remove(removed);
        foreach (var (slot, before) in affected)
        {
            var task = Tasks[slot].Task;
            draft.Write(slot, task with { Assignments = [.. task.Assignments.Where(x => !removed.Contains(x.ResourceId))] }, GanttChangeParts.Assignments);
            Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Assignments);
            Recount(slot, before);
        }
    }

    public void ReplaceResource(GanttResource resource) => ReplaceResources([resource]);

    public void ReplaceResources(IReadOnlyList<GanttResource> list)
    {
        foreach (var resource in list)
        {
            if (!HasResource(resource.Id))
            {
                throw MissingResource(resource.Id);
            }

            CheckResource(resource);
        }

        CheckParents(list);
        foreach (var resource in list)
        {
            var parts = SnapshotContent.PartsOf(FindResource(resource.Id)!, resource);
            if (parts == GanttChangeParts.None)
            {
                continue;
            }

            var affected = (parts & GanttChangeParts.Calendar) != GanttChangeParts.None ? AssignedTo(x => String.Equals(x, resource.Id, StringComparison.Ordinal)) : [];
            draft.EditResources().Replace(resource);
            Changes.Resources.MarkUpdated(resource.Id, parts);
            foreach (var (slot, before) in affected)
            {
                draft.Refresh(slot);
                Recount(slot, before);
            }
        }
    }

    public void SetCalendar(GanttCalendar value)
    {
        value = Normalize(value);
        var list = Calendars.List;
        var index = list.Select(static x => x.Id).ToList().IndexOf(value.Id);
        SetCalendars(index >= 0 ? list.SetItem(index, value) : list.Add(value), value.Id);
    }

    public void SetCalendars(IEnumerable<GanttCalendar> values, string projectId)
    {
        ImmutableArray<GanttCalendar> list = [.. values.Select(Normalize)];
        if (CalendarRules.Problem(list, projectId) is { } problem)
        {
            throw new GanttException(problem);
        }

        if (String.Equals(projectId, Calendars.ProjectId, StringComparison.Ordinal) && (list.Length == Calendars.List.Length) && list.Zip(Calendars.List).All(static x => SnapshotContent.Same(x.First, x.Second)))
        {
            return;
        }

        (int Slot, WorkCalendar Work)[] before = Patching ? [] : [.. Slots().Where(IsRecounted).Select(x => (x, draft.WorkAt(x)))];
        var removed = Calendars.List.Select(static x => x.Id).Except(list.Select(static x => x.Id), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        SetCalendars(new CalendarIndex(list, projectId, Calendars));
        if (Patching)
        {
            return;
        }

        if (removed.Count > 0)
        {
            foreach (var slot in Slots().Where(x => (Tasks[x].Task.CalendarId is { } id) && removed.Contains(id)).ToArray())
            {
                draft.Write(slot, Tasks[slot].Task with { CalendarId = null }, GanttChangeParts.Calendar);
                Changes.Tasks.MarkUpdated(IdOf(slot), GanttChangeParts.Calendar);
            }

            foreach (var resource in draft.Resources.Items.Where(x => (x.CalendarId is { } id) && removed.Contains(id)))
            {
                draft.EditResources().Replace(resource with { CalendarId = null });
                Changes.Resources.MarkUpdated(resource.Id, GanttChangeParts.Calendar);
            }
        }

        foreach (var (slot, work) in before)
        {
            Recount(slot, work);
        }
    }

    public void SetCalendars(CalendarIndex value)
    {
        draft.SetCalendars(value);
        Changes.CalendarChanged = true;
        pushAll = true;
    }

    public void SetStatusDate(DateTime? value)
    {
        if (draft.StatusDate != value)
        {
            draft.StatusDate = value;
            Changes.StatusDateChanged = true;
        }
    }

    public int PushedCount => pushed.Count;

    public void Reschedule() => pushAll = true;

    public void Correct(GanttSnapshot source, Func<GanttTask?, GanttTask, GanttTask> correct)
    {
        string[] ids = [.. Changes.Tasks.Added, .. Changes.Tasks.Updated.Keys];
        foreach (var id in ids)
        {
            var task = Find(id)!;
            var corrected = correct(source.Find(id), task);
            if (!String.Equals(corrected.Id, task.Id, StringComparison.Ordinal) || !String.Equals(corrected.ParentId, task.ParentId, StringComparison.Ordinal))
            {
                throw new GanttException($"The ID and the parent of the task '{id}' cannot be corrected.") { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            }

            if (IsGroup(id))
            {
                corrected = corrected with { Start = task.Start, Finish = task.Finish, Progress = task.Progress };
            }
            else if (corrected.Finish < corrected.Start)
            {
                throw new GanttException(FinishBeforeStart(id).Message) { Reason = new GanttReason(GanttReasonKind.FinishBeforeStart) };
            }

            try
            {
                ReplaceTask(corrected);
            }
            catch (GanttException ex)
            {
                throw new GanttException(ex.Message, ex) { Reason = new GanttReason(GanttReasonKind.NotAllowed) };
            }
        }
    }

    public void Complete()
    {
        if (pushAll || (pushFrom.Count > 0) || (regroup.Count > 0))
        {
            Push();
            CheckWritten();
        }

        draft.Recheck();
    }

    public GanttSnapshot Build(long version) => draft.Build(version);

    private static GanttTask Normalize(GanttTask task) => task.Assignments.IsDefault ? task with { Assignments = [] } : task;

    private static GanttCalendar Normalize(GanttCalendar value) => CalendarRules.Normalize(value);

    private static void CheckResource(GanttResource resource)
    {
        if ((resource.Color is { } color) && !ColorValues.IsColor(color))
        {
            throw new GanttException($"The color '{color}' of the resource '{resource.Id}' is not a CSS color.");
        }

        if (resource.MaxUnits < 0)
        {
            throw new GanttException($"The max units {resource.MaxUnits} of the resource '{resource.Id}' are below zero.");
        }
    }

    private void CheckParents(IReadOnlyList<GanttResource> list)
    {
        var planned = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var resource in list)
        {
            planned[resource.Id] = resource.ParentId;
        }

        var done = new HashSet<string>(StringComparer.Ordinal);
        var path = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in list)
        {
            path.Clear();
            for (var id = resource.Id; (id is not null) && !done.Contains(id); id = planned.TryGetValue(id, out var parentId) ? parentId : FindResource(id)!.ParentId)
            {
                if (!planned.ContainsKey(id) && !HasResource(id))
                {
                    throw MissingResource(id);
                }

                if (!path.Add(id))
                {
                    throw new GanttException($"The parents of the resource '{id}' make a cycle.");
                }
            }

            done.UnionWith(path);
        }
    }

    private static GanttException MilestoneParent(string id) => new($"The milestone '{id}' cannot have children.");

    private static GanttException GroupSuccessor(string id) => new($"The group '{id}' can follow only finish-to-start and start-to-start dependencies.");

    private static GanttException GroupValues(string id) => new($"The dates and progress of the group '{id}' come from its children.");

    private static GanttException GroupConstraint(string id) => new($"The group '{id}' cannot take a constraint.");

    private static GanttException FinishBeforeStart(string id) => new($"The task '{id}' would finish before it starts.");

    private static GanttException Cycle() => new("The dependencies would make a cycle.");

    private static GanttException MissingDependency(GanttDependencyKey key) => new($"There is no dependency from '{key.PredecessorId}' to '{key.SuccessorId}'.");

    private static GanttException MissingResource(string id) => new($"The resource '{id}' does not exist.");

    private string IdOf(int slot) => Tasks[slot].Task.Id;

    private int Require(string id) => Tasks.SlotOf(id) is >= 0 and var slot ? slot : throw new GanttException($"The task '{id}' does not exist.");

    private GanttTask RequireLeaf(string id) => Tasks[Require(id)] is { IsGroup: false } node ? node.Task : throw GroupValues(id);

    private int IndexIn(int parent, string id) => Tasks.SlotOf(id) is >= 0 and var slot ? Tasks[parent].Children.Items.IndexOf(slot) : -1;

    private IEnumerable<int> Slots() => Tasks.Subtree(TaskTable.Root).Skip(1);

    private (int Slot, WorkCalendar Work)[] AssignedTo(Func<string, bool> included) =>
        [.. Slots().Where(x => Tasks[x].Task.Assignments.Any(a => included(a.ResourceId))).Select(x => (x, draft.WorkAt(x)))];

    private DateTime StartOf(GanttTask task) => task.Kind == GanttTaskKind.Milestone ? WorkOf(task).Snap(task.Start, TimeSide.Start) : task.Start;

    private WorkCalendar WorkOf(GanttTask task) => WorkOf(task, IsGroup(task.Id));

    private bool IsRecounted(int slot) => Tasks[slot] is { IsGroup: false, Task: { Mode: not GanttTaskMode.Manual, Kind: GanttTaskKind.Task } };

    private void Recount(int slot, WorkCalendar before)
    {
        if (Patching)
        {
            return;
        }

        var after = draft.WorkAt(slot);
        if (before.SameSchedule(after))
        {
            return;
        }

        pushFrom.Add(slot);
        if (!IsRecounted(slot))
        {
            return;
        }

        var task = Tasks[slot].Task;
        var duration = before.Days(task.Start, task.Finish);
        if (!(duration > 0))
        {
            return;
        }

        var start = after.Snap(task.Start, TimeSide.Start);
        var finish = ScheduleRules.FinishFrom(after, start, duration);
        if ((start != task.Start) || (finish != task.Finish))
        {
            draft.Write(slot, task with { Start = start, Finish = finish }, GanttChangeParts.Dates);
            Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Dates);
        }
    }

    public bool IsDescendant(string id, string ancestorId) =>
        (Tasks.SlotOf(id) is >= 0 and var slot) && (Tasks.SlotOf(ancestorId) is >= 0 and var ancestor) && Tasks.IsDescendant(slot, ancestor);

    private List<int> DescendantsOf(int slot)
    {
        var result = new List<int>();
        var stack = new Stack<int>();
        stack.Push(slot);
        while (stack.TryPop(out var current))
        {
            var children = Tasks[current].Children;
            for (var i = children.Count - 1; i >= 0; i--)
            {
                result.Add(children[i]);
                stack.Push(children[i]);
            }
        }

        return result;
    }

    private void Shift(string id, Func<WorkCalendar, GanttTask, DateTime> start, bool none)
    {
        var slot = Require(id);
        Changes.Targets.Add(id);
        if (none)
        {
            return;
        }

        foreach (var member in Tasks.Subtree(slot))
        {
            if (Tasks[member].IsGroup)
            {
                continue;
            }

            var leaf = Tasks[member].Task;
            var work = draft.WorkAt(member);
            var (newStart, finish) = ScheduleRules.MoveTo(work, leaf, start(work, leaf));
            WriteTask(leaf, leaf with { Start = newStart, Finish = finish }, false);
        }
    }

    private void CheckTask(GanttTask task, bool group)
    {
        if (!Enum.IsDefined(task.Kind) || !Enum.IsDefined(task.Mode) || ((task.Constraint is { } constraint) && !Enum.IsDefined(constraint.Type)))
        {
            throw new GanttException($"The kind, mode or constraint type of the task '{task.Id}' is not defined.");
        }

        if (!group)
        {
            if (task.Finish < task.Start)
            {
                throw FinishBeforeStart(task.Id);
            }

            if ((task.Kind == GanttTaskKind.Milestone) && (task.Start != task.Finish))
            {
                throw new GanttException($"The milestone '{task.Id}' must start and finish at the same time.");
            }

            if (task.Progress is < 0 or > 100)
            {
                throw new GanttException($"The progress {task.Progress} of the task '{task.Id}' is out of the range from 0 to 100.");
            }
        }

        if ((task.Color is { } color) && !ColorValues.IsColor(color))
        {
            throw new GanttException($"The color '{color}' of the task '{task.Id}' is not a CSS color.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assignment in task.Assignments)
        {
            var resourceId = assignment.ResourceId;
            if (!HasResource(resourceId))
            {
                throw MissingResource(resourceId);
            }

            if (!seen.Add(resourceId))
            {
                throw new GanttException($"The resource '{resourceId}' is assigned to the task '{task.Id}' more than once.");
            }

            if (assignment.Units < 0)
            {
                throw new GanttException($"The units {assignment.Units} of the resource '{resourceId}' in the task '{task.Id}' are below zero.");
            }
        }

        if ((task.Data is not null) && (task.Data is not JsonElement) && ((dataType is null) || !dataType.Type.IsInstanceOfType(task.Data)))
        {
            throw new GanttException($"The data of the task '{task.Id}' is not of the data type of the Gantt.");
        }
    }

    private void CheckDependency(GanttDependency dependency)
    {
        var predecessor = Require(dependency.PredecessorId);
        var successor = Require(dependency.SuccessorId);
        if (predecessor == successor)
        {
            throw new GanttException($"The task '{dependency.PredecessorId}' cannot depend on itself.");
        }

        if (Tasks.IsDescendant(successor, predecessor) || Tasks.IsDescendant(predecessor, successor))
        {
            throw new GanttException($"The tasks '{dependency.PredecessorId}' and '{dependency.SuccessorId}' are an ancestor and a descendant.");
        }

        if (!Enum.IsDefined(dependency.Type) || !Enum.IsDefined(dependency.Lag.Unit))
        {
            throw new GanttException($"The type or lag unit of the dependency from '{dependency.PredecessorId}' to '{dependency.SuccessorId}' is not defined.");
        }

        var limit = Dates.MaxLagOf(dependency.Lag.Unit);
        if (!(Math.Abs(dependency.Lag.Value) <= limit))
        {
            throw new GanttException($"The lag {dependency.Lag.Value} is out of the range from {-limit} to {limit}.");
        }

        if (Tasks[successor].IsGroup && IsFinishBound(dependency.Type))
        {
            throw GroupSuccessor(dependency.SuccessorId);
        }
    }

    private GanttLink? FinishBound(int slot)
    {
        foreach (var link in Tasks[slot].Incoming.Items)
        {
            if (IsFinishBound(link.Dependency.Type))
            {
                return link;
            }
        }

        return null;
    }

    private GanttLink? FamilyLink(int parent, int[] moved)
    {
        GanttLink? found = null;
        for (var current = parent; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            foreach (var link in Tasks[current].Incoming.Items)
            {
                found = IsMoved(link.From) && (link.Order < (found?.Order ?? Int64.MaxValue)) ? link : found;
            }

            foreach (var link in Tasks[current].Outgoing.Items)
            {
                found = IsMoved(link.To) && (link.Order < (found?.Order ?? Int64.MaxValue)) ? link : found;
            }
        }

        return found;

        bool IsMoved(int slot) => Array.Exists(moved, x => (x == slot) || Tasks.IsDescendant(slot, x));
    }

    private void CheckMoved(int[] moved)
    {
        foreach (var children in moved.GroupBy(x => Tasks[x].Parent).Where(static x => x.Key != TaskTable.Root))
        {
            var family = FamilyLink(children.Key, [.. children]);
            var bound = FinishBound(children.Key);
            if ((family is not null) && ((bound is null) || (family.Order <= bound.Order)))
            {
                throw new GanttException($"The tasks '{family.Dependency.PredecessorId}' and '{family.Dependency.SuccessorId}' would be an ancestor and a descendant.");
            }

            if (bound is not null)
            {
                throw GroupSuccessor(bound.Dependency.SuccessorId);
            }
        }

        if ((moved.Length > 0) && !draft.Join(moved))
        {
            throw Cycle();
        }
    }

    private bool Relocate(string id, string? parentId, string? beforeId, bool check = true)
    {
        var slot = Require(id);
        var parent = TaskTable.Root;
        if (parentId is not null)
        {
            parent = Require(parentId);
            if ((parent == slot) || Tasks.IsDescendant(parent, slot))
            {
                throw new GanttException($"The task '{id}' cannot be moved under itself.");
            }

            if (Tasks[parent].Task.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }
        }

        var index = beforeId is null ? Tasks[parent].Children.Count : String.Equals(beforeId, id, StringComparison.Ordinal) ? -1 : IndexIn(parent, beforeId);
        if (index < 0)
        {
            throw new GanttException($"The task '{beforeId}' is not a child of the new parent.");
        }

        var oldParent = Tasks[slot].Parent;
        if (parent == oldParent)
        {
            var oldIndex = Tasks[parent].Children.Items.IndexOf(slot);
            index -= index > oldIndex ? 1 : 0;
            if (index == oldIndex)
            {
                return false;
            }

            draft.Move(slot, parent, index);
            return true;
        }

        var saved = check ? draft.Save() : default;
        draft.Move(slot, parent, index);
        draft.Write(slot, Tasks[slot].Task with { ParentId = parentId }, GanttChangeParts.Parent);
        if (!check)
        {
            return true;
        }

        try
        {
            CheckMoved([slot]);
        }
        catch (GanttException)
        {
            draft.Restore(saved);
            throw;
        }

        MarkParentChange(slot, oldParent);
        return true;
    }

    private void MarkAdded(GanttDependency dependency)
    {
        Changes.Dependencies.MarkAdded(dependency.Key);
        pushFrom.Add(Tasks.SlotOf(dependency.SuccessorId));
    }

    private void MarkParentChange(int slot, int oldParent)
    {
        pushFrom.Add(slot);
        regroup.Add(oldParent);
        regroup.Add(Tasks[slot].Parent);
    }

    private void WriteTask(GanttTask original, GanttTask updated, bool target = true)
    {
        CheckTask(updated, false);
        if (target)
        {
            Changes.Targets.Add(updated.Id);
        }

        var parts = SnapshotContent.PartsOf(original, updated);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        var slot = Require(updated.Id);
        if ((parts & GanttChangeParts.Dates) != GanttChangeParts.None)
        {
            Remember(slot, original, updated);
        }

        draft.Write(slot, updated, parts);
        Changes.Tasks.MarkUpdated(updated.Id, parts);
        pushFrom.Add(slot);
    }

    private void Remember(int slot, GanttTask original, GanttTask updated) =>
        written[slot] = (written.TryGetValue(slot, out var entry) ? entry.Original : original, updated);

    private void Push()
    {
        if (!draft.Rank())
        {
            throw Cycle();
        }

        var graph = new TaskGraph(Tasks);
        var started = new HashSet<int>();
        foreach (var slot in pushAll ? Slots() : pushFrom.Where(x => Tasks.At(x) is not null))
        {
            if (!Patching)
            {
                started.Add(TaskGraph.In(slot));
            }
            else if (Tasks[slot].Parent is var parent and not TaskTable.Root)
            {
                started.Add(graph.Out(parent));
            }
        }

        foreach (var slot in pushAll ? Slots() : regroup.Where(x => (x != TaskTable.Root) && (Tasks.At(x) is not null)))
        {
            started.Add(graph.Out(slot));
        }

        var reached = new HashSet<int>(started);
        var waiting = new PriorityQueue<int, Rank>(started.Select(x => (x, graph.RankOf(x))));
        while (waiting.TryDequeue(out var node, out _))
        {
            var slot = TaskGraph.SlotOf(node);
            var changed = TaskGraph.IsOut(node) ? Aggregate(slot) : Tasks[slot].IsGroup || (!Patching && Place(slot));
            var count = graph.NextCount(node);
            for (var i = 0; i < count; i++)
            {
                var next = graph.Next(node, i);
                if ((next >= 0) && (Patching ? TaskGraph.IsOut(next) : changed || started.Contains(node) || (TaskGraph.IsOut(node) && TaskGraph.IsOut(next))) && reached.Add(next))
                {
                    waiting.Enqueue(next, graph.RankOf(next));
                }
            }
        }

        pushFrom.Clear();
        regroup.Clear();
        pushAll = false;
    }

    private void CheckWritten()
    {
        foreach (var (slot, (original, updated)) in written)
        {
            if (Tasks.At(slot)?.Task is not { } task)
            {
                continue;
            }

            var startMoved = (updated.Start != original.Start) && (task.Start != updated.Start);
            var finishMoved = (updated.Finish != original.Finish) && (task.Finish != updated.Finish);
            var reason = updated.Constraint?.Type switch
            {
                GanttConstraintType.MustStartOn when startMoved => GanttReasonKind.FixedByConstraint,
                GanttConstraintType.MustFinishOn when finishMoved => GanttReasonKind.FixedByConstraint,
                _ when startMoved && compacted.Contains(slot) => GanttReasonKind.FixedByMode,
                _ => (GanttReasonKind?)null
            };
            if (reason is { } kind)
            {
                throw new GanttException($"The task '{task.Id}' cannot be moved because of its {(kind == GanttReasonKind.FixedByMode ? "mode" : "constraint")}.") { Reason = new GanttReason(kind) };
            }
        }

        written.Clear();
        compacted.Clear();
    }

    private bool Place(int slot)
    {
        var task = Tasks[slot].Task;
        if (!ConstraintRules.IsMoving(task))
        {
            return false;
        }

        var work = draft.WorkAt(slot);
        var lagWork = Calendars.Of(task.CalendarId);
        DateTime? startBound = null;
        DateTime? finishBound = null;
        for (var current = slot; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            foreach (var link in Tasks[current].Incoming.Items)
            {
                var (end, bound) = ScheduleRules.Bound(lagWork, work, link.Dependency, Tasks[link.From].Task, task);
                if (end == GanttTaskEnd.Start)
                {
                    startBound = ScheduleRules.Max(startBound, bound);
                }
                else
                {
                    finishBound = ScheduleRules.Max(finishBound, bound);
                }
            }
        }

        if (ConstraintRules.FixedStart(work, task) is not { } target)
        {
            var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
            var earliest = ScheduleRules.EarliestStart(work, task, ScheduleRules.Max(startBound, lowerStart), ScheduleRules.Max(finishBound, lowerFinish));
            if ((task.Mode == GanttTaskMode.AsSoonAsPossible) && (earliest is not null))
            {
                compacted.Add(slot);
            }

            target = (task.Mode == GanttTaskMode.AsSoonAsPossible) || ((earliest is { } value) && (work.Compare(value, task.Start) > 0)) ? earliest ?? task.Start : task.Start;
            if ((ConstraintRules.LatestStart(work, task) is { } latest) && (work.Compare(target, latest) > 0))
            {
                target = latest;
            }
        }

        if (target == task.Start)
        {
            return false;
        }

        var (start, finish) = ScheduleRules.MoveTo(work, task, target);
        draft.Write(slot, task with { Start = start, Finish = finish }, GanttChangeParts.Dates);
        Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Dates);
        pushed.Add(slot);
        return true;
    }

    private bool Aggregate(int slot)
    {
        var span = Tasks.Tighten(slot);
        var group = Tasks[slot].Task;
        var progress = Tasks[slot].Totals.Progress;
        var parts = GanttChangeParts.None;
        if ((span.Start != group.Start) || (span.Finish != group.Finish))
        {
            parts |= GanttChangeParts.Dates;
        }

        if (progress != group.Progress)
        {
            parts |= GanttChangeParts.Progress;
        }

        if (parts != GanttChangeParts.None)
        {
            draft.Write(slot, group with { Start = span.Start, Finish = span.Finish, Progress = progress }, parts);
            Changes.Tasks.MarkUpdated(group.Id, parts);
        }

        return parts != GanttChangeParts.None;
    }
}
