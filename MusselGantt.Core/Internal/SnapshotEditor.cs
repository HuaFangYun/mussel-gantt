namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

internal sealed class SnapshotEditor
{
    private const GanttChangeParts PushParts =
        GanttChangeParts.Dates | GanttChangeParts.Progress | GanttChangeParts.Mode | GanttChangeParts.Kind | GanttChangeParts.Parent | GanttChangeParts.Constraint | GanttChangeParts.Calendar;

    private readonly Dictionary<string, GanttTask> tasks;

    private readonly Dictionary<string, List<string>> children = new(StringComparer.Ordinal);

    private readonly List<string> roots = [];

    private readonly List<GanttDependency> dependencies;

    private readonly Dictionary<GanttDependencyKey, GanttDependency> dependencyByKey;

    private readonly List<GanttResource> resources;

    private readonly Dictionary<string, GanttResource> resourceById;

    private Dictionary<string, int>? resourcePositions;

    private readonly HashSet<string> pushFrom = new(StringComparer.Ordinal);

    private readonly HashSet<string> regroup = new(StringComparer.Ordinal);

    private readonly HashSet<string> pushed = new(StringComparer.Ordinal);

    private readonly Dictionary<string, (GanttTask Original, GanttTask Written)> written = new(StringComparer.Ordinal);

    private readonly HashSet<string> compacted = new(StringComparer.Ordinal);

    private readonly HashSet<string> taken = new(StringComparer.Ordinal);

    private readonly JsonTypeInfo? dataType;

    private DateTime? statusDate;

    private bool pushAll;

    public SnapshotEditor(GanttSnapshot source, JsonTypeInfo? dataType)
    {
        this.dataType = dataType;
        tasks = new Dictionary<string, GanttTask>(source.Tasks.Length, StringComparer.Ordinal);
        foreach (var task in source.Tasks)
        {
            tasks[task.Id] = task;
            ChildrenOf(task.ParentId).Add(task.Id);
        }

        dependencies = [.. source.Dependencies];
        dependencyByKey = dependencies.ToDictionary(static x => x.Key);
        resources = [.. source.Resources];
        resourceById = resources.ToDictionary(static x => x.Id, StringComparer.Ordinal);
        Calendars = source.CalendarIndex;
        statusDate = source.StatusDate;
    }

    public ChangeSet Changes { get; } = new();

    public bool Patching { get; init; }

    public WorkCalendar Work => Calendars.ProjectWork;

    public CalendarIndex Calendars { get; private set; }

    public WorkCalendar WorkOf(GanttTask task, bool group) => Calendars.WorkOf(task, group, resourceById);

    public GanttTask? Find(string id) => tasks.GetValueOrDefault(id);

    public bool HasResource(string id) => resourceById.ContainsKey(id);

    public GanttResource? FindResource(string id) => resourceById.GetValueOrDefault(id);

    public GanttDependency? FindDependency(GanttDependencyKey key) => dependencyByKey.GetValueOrDefault(key);

    public bool IsGroup(string id) => children.TryGetValue(id, out var list) && (list.Count > 0);

    public IReadOnlyList<string> ChildIds(string? parentId) => ChildrenOf(parentId);

    public void AddTask(GanttTask task, string? beforeId)
    {
        task = Normalize(task);
        if (String.IsNullOrEmpty(task.Id))
        {
            throw new GanttException("The ID of a task is empty.");
        }

        if (tasks.ContainsKey(task.Id))
        {
            throw new GanttException($"The task '{task.Id}' already exists.");
        }

        if (task.ParentId is { } parentId)
        {
            var parent = Require(parentId);
            if (parent.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }

            if (dependencies.Any(x => String.Equals(x.SuccessorId, parentId, StringComparison.Ordinal) && IsFinishBound(x.Type)))
            {
                throw GroupSuccessor(parentId);
            }
        }

        CheckTask(task, false);
        var siblings = ChildrenOf(task.ParentId);
        siblings.Insert(PositionOf(siblings, beforeId), task.Id);
        tasks[task.Id] = task;
        Changes.Tasks.MarkAdded(task.Id);
        Changes.Targets.Add(task.Id);
        pushFrom.Add(task.Id);
    }

    public void TakeTask(GanttTask task)
    {
        AddTask(task, null);
        taken.Add(task.Id);
    }

    public void ReplaceTask(GanttTask task)
    {
        task = Normalize(task);
        var original = Require(task.Id);
        var group = IsGroup(task.Id);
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
            Remember(original, task);
        }

        var before = WorkOf(original);
        tasks[task.Id] = task;
        Changes.Tasks.MarkUpdated(task.Id, parts);
        Changes.Targets.Add(task.Id);
        if ((parts & PushParts) != GanttChangeParts.None)
        {
            pushFrom.Add(task.Id);
        }

        if (((parts & (GanttChangeParts.Calendar | GanttChangeParts.Assignments)) != GanttChangeParts.None) && ((parts & GanttChangeParts.Dates) == GanttChangeParts.None) && !taken.Contains(task.Id))
        {
            Recount(task, before);
        }
    }

    public void DeleteTasks(IEnumerable<string> ids)
    {
        var removed = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var id in ids)
        {
            Require(id);
            Changes.Targets.Add(id);
            if (removed.Add(id))
            {
                order.Add(id);
                foreach (var descendant in DescendantsOf(id))
                {
                    if (removed.Add(descendant))
                    {
                        order.Add(descendant);
                    }
                }
            }
        }

        foreach (var id in order)
        {
            var parentId = tasks[id].ParentId;
            if ((parentId is null) || !removed.Contains(parentId))
            {
                ChildrenOf(parentId).Remove(id);
                if (parentId is not null)
                {
                    regroup.Add(parentId);
                }
            }
        }

        foreach (var id in order)
        {
            tasks.Remove(id);
            children.Remove(id);
            Changes.Tasks.MarkDeleted(id);
        }

        foreach (var dependency in dependencies.Where(x => removed.Contains(x.PredecessorId) || removed.Contains(x.SuccessorId)).ToArray())
        {
            dependencies.Remove(dependency);
            dependencyByKey.Remove(dependency.Key);
            Changes.Dependencies.MarkDeleted(dependency.Key);
            if (!removed.Contains(dependency.SuccessorId))
            {
                pushFrom.Add(dependency.SuccessorId);
            }
        }
    }

    public void MoveTask(string id, string? parentId, string? beforeId)
    {
        var original = Require(id);
        if (!Relocate(id, parentId, beforeId))
        {
            return;
        }

        var parentChanged = !String.Equals(original.ParentId, parentId, StringComparison.Ordinal);
        Changes.Tasks.MarkUpdated(id, parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
        Changes.Targets.Add(id);
    }

    public void MoveTasks(IReadOnlyList<string> ids, string? parentId, string? beforeId)
    {
        var moved = new List<(GanttTask Task, int Index)>(ids.Count);
        try
        {
            foreach (var id in ids)
            {
                var original = Require(id);
                var index = ChildrenOf(original.ParentId).IndexOf(id);
                if (Relocate(id, parentId, beforeId, false))
                {
                    moved.Add((original, index));
                }
            }

            if (moved.Exists(x => !String.Equals(x.Task.ParentId, parentId, StringComparison.Ordinal)))
            {
                CheckFamily();
            }
        }
        catch (GanttException)
        {
            for (var i = moved.Count - 1; i >= 0; i--)
            {
                var (task, index) = moved[i];
                ChildrenOf(parentId).Remove(task.Id);
                ChildrenOf(task.ParentId).Insert(index, task.Id);
                tasks[task.Id] = task;
            }

            throw;
        }

        foreach (var (task, _) in moved)
        {
            var parentChanged = !String.Equals(task.ParentId, parentId, StringComparison.Ordinal);
            if (parentChanged)
            {
                MarkParentChange(task.Id, task.ParentId);
            }

            Changes.Tasks.MarkUpdated(task.Id, parentChanged ? GanttChangeParts.Parent | GanttChangeParts.Order : GanttChangeParts.Order);
            Changes.Targets.Add(task.Id);
        }
    }

    public void Indent(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' has no sibling above it.");
        }

        MoveTask(id, siblings[index - 1], null);
    }

    public void Outdent(string id)
    {
        var task = Require(id);
        if (task.ParentId is not { } parentId)
        {
            throw new GanttException($"The task '{id}' is at the top level.");
        }

        var parent = tasks[parentId];
        var siblings = ChildrenOf(parentId);
        var following = siblings.Skip(siblings.IndexOf(id) + 1).ToArray();
        var outer = ChildrenOf(parent.ParentId);
        var parentIndex = outer.IndexOf(parentId);
        MoveTask(id, parent.ParentId, parentIndex + 1 < outer.Count ? outer[parentIndex + 1] : null);
        foreach (var next in following)
        {
            MoveTask(next, id, null);
        }
    }

    public void MoveUp(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index <= 0)
        {
            throw new GanttException($"The task '{id}' is the first of its siblings.");
        }

        MoveTask(id, task.ParentId, siblings[index - 1]);
    }

    public void MoveDown(string id)
    {
        var task = Require(id);
        var siblings = ChildrenOf(task.ParentId);
        var index = siblings.IndexOf(id);
        if (index >= siblings.Count - 1)
        {
            throw new GanttException($"The task '{id}' is the last of its siblings.");
        }

        MoveTask(id, task.ParentId, index + 2 < siblings.Count ? siblings[index + 2] : null);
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
        var start = StartOfTask(task);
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
        var start = StartOfTask(task);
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

    public void AddDependency(GanttDependency dependency)
    {
        CheckDependency(dependency);
        var key = dependency.Key;
        if (dependencyByKey.ContainsKey(key) || dependencyByKey.ContainsKey(new GanttDependencyKey(key.SuccessorId, key.PredecessorId)))
        {
            throw new GanttException($"A dependency between '{key.PredecessorId}' and '{key.SuccessorId}' already exists.");
        }

        var graph = new ScheduleGraph(tasks, children, dependencies);
        if (graph.Reaches(graph.Index[key.SuccessorId], graph.Out(graph.Index[key.PredecessorId])))
        {
            throw Cycle();
        }

        dependencies.Add(dependency);
        dependencyByKey[key] = dependency;
        Changes.Dependencies.MarkAdded(key);
        pushFrom.Add(key.SuccessorId);
    }

    public CycleGuard CreateCycleGuard(IEnumerable<GanttDependency> candidates) => new(tasks, children, candidates);

    public void AddCheckedDependency(GanttDependency dependency)
    {
        dependencies.Add(dependency);
        dependencyByKey[dependency.Key] = dependency;
        Changes.Dependencies.MarkAdded(dependency.Key);
        pushFrom.Add(dependency.SuccessorId);
    }

    public void RemoveDependency(GanttDependencyKey key)
    {
        if (!dependencyByKey.Remove(key, out var dependency))
        {
            throw MissingDependency(key);
        }

        dependencies.Remove(dependency);
        Changes.Dependencies.MarkDeleted(key);
        pushFrom.Add(key.SuccessorId);
    }

    public void ReplaceDependency(GanttDependency dependency)
    {
        var key = dependency.Key;
        if (!dependencyByKey.TryGetValue(key, out var original))
        {
            throw MissingDependency(key);
        }

        CheckDependency(dependency);
        var parts = SnapshotContent.PartsOf(original, dependency);
        if (parts == GanttChangeParts.None)
        {
            return;
        }

        dependencies[dependencies.IndexOf(original)] = dependency;
        dependencyByKey[key] = dependency;
        Changes.Dependencies.MarkUpdated(key, parts);
        pushFrom.Add(key.SuccessorId);
    }

    public void SetPredecessors(string successorId, IEnumerable<GanttDependency> items)
    {
        Require(successorId);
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

        foreach (var dependency in dependencies.Where(x => String.Equals(x.SuccessorId, successorId, StringComparison.Ordinal) && !seen.Contains(x.PredecessorId)).ToArray())
        {
            RemoveDependency(dependency.Key);
        }

        foreach (var dependency in list)
        {
            if (dependencyByKey.ContainsKey(dependency.Key))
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

        if (resourceById.ContainsKey(resource.Id))
        {
            throw new GanttException($"The resource '{resource.Id}' already exists.");
        }

        CheckResource(resource);
        CheckParents([resource]);
        var position = beforeId is null ? resources.Count : resources.FindIndex(x => String.Equals(x.Id, beforeId, StringComparison.Ordinal));
        if (position < 0)
        {
            throw new GanttException($"The resource '{beforeId}' does not exist.");
        }

        if (position == resources.Count)
        {
            resourcePositions?.Add(resource.Id, position);
        }
        else
        {
            resourcePositions = null;
        }

        resources.Insert(position, resource);
        resourceById[resource.Id] = resource;
        Changes.Resources.MarkAdded(resource.Id);
    }

    public void DeleteResources(IEnumerable<string> ids)
    {
        var removed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!resourceById.ContainsKey(id))
            {
                throw MissingResource(id);
            }

            removed.Add(id);
        }

        foreach (var id in removed)
        {
            Changes.Resources.MarkDeleted(id);
        }

        var affected = tasks.Values.Where(x => x.Assignments.Any(a => removed.Contains(a.ResourceId))).Select(x => (Task: x, Work: WorkOf(x))).ToArray();
        var adopted = resources.Where(x => !removed.Contains(x.Id) && (x.ParentId is { } parentId) && removed.Contains(parentId)).ToArray();
        foreach (var child in adopted)
        {
            var parentId = child.ParentId;
            while ((parentId is not null) && removed.Contains(parentId))
            {
                parentId = resourceById[parentId].ParentId;
            }

            var updated = child with { ParentId = parentId };
            resources[PositionOf(child.Id)] = updated;
            resourceById[child.Id] = updated;
            Changes.Resources.MarkUpdated(child.Id, GanttChangeParts.Parent);
        }

        foreach (var id in removed)
        {
            resourceById.Remove(id);
        }

        resources.RemoveAll(x => removed.Contains(x.Id));
        resourcePositions = null;
        foreach (var (task, before) in affected)
        {
            var updated = task with { Assignments = [.. task.Assignments.Where(x => !removed.Contains(x.ResourceId))] };
            tasks[task.Id] = updated;
            Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Assignments);
            Recount(updated, before);
        }
    }

    public void ReplaceResource(GanttResource resource) => ReplaceResources([resource]);

    public void ReplaceResources(IReadOnlyList<GanttResource> list)
    {
        foreach (var resource in list)
        {
            if (!resourceById.ContainsKey(resource.Id))
            {
                throw MissingResource(resource.Id);
            }

            CheckResource(resource);
        }

        CheckParents(list);
        foreach (var resource in list)
        {
            var original = resourceById[resource.Id];
            var parts = SnapshotContent.PartsOf(original, resource);
            if (parts == GanttChangeParts.None)
            {
                continue;
            }

            var affected = (parts & GanttChangeParts.Calendar) != GanttChangeParts.None
                ? tasks.Values.Where(x => x.Assignments.Any(a => String.Equals(a.ResourceId, resource.Id, StringComparison.Ordinal))).Select(x => (Task: x, Work: WorkOf(x))).ToArray()
                : [];
            resources[PositionOf(resource.Id)] = resource;
            resourceById[resource.Id] = resource;
            Changes.Resources.MarkUpdated(resource.Id, parts);
            foreach (var (task, before) in affected)
            {
                Recount(task, before);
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

        var before = Patching ? [] : tasks.Values.Where(IsRecounted).Select(x => (x.Id, Work: WorkOf(x))).ToArray();
        var removed = Calendars.List.Select(static x => x.Id).Except(list.Select(static x => x.Id), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        Calendars = new CalendarIndex(list, projectId, Calendars);
        Changes.CalendarChanged = true;
        if (Patching)
        {
            return;
        }

        if (removed.Count > 0)
        {
            foreach (var task in tasks.Values.Where(x => (x.CalendarId is { } id) && removed.Contains(id)).ToArray())
            {
                tasks[task.Id] = task with { CalendarId = null };
                Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Calendar);
            }

            foreach (var resource in resources.Where(x => (x.CalendarId is { } id) && removed.Contains(id)).ToArray())
            {
                var updated = resource with { CalendarId = null };
                resources[PositionOf(resource.Id)] = updated;
                resourceById[resource.Id] = updated;
                Changes.Resources.MarkUpdated(resource.Id, GanttChangeParts.Calendar);
            }
        }

        foreach (var (id, work) in before)
        {
            Recount(tasks[id], work);
        }

        pushAll = true;
    }

    public void SetStatusDate(DateTime? value)
    {
        if (statusDate != value)
        {
            statusDate = value;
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
            var task = tasks[id];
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
        if (!pushAll && (pushFrom.Count == 0) && (regroup.Count == 0))
        {
            return;
        }

        var graph = new ScheduleGraph(tasks, children, dependencies);
        var count = graph.Ids.Length;
        var starts = new List<int>();
        if (pushAll)
        {
            for (var node = 0; node < graph.NodeCount; node++)
            {
                if (graph.IsActive(node))
                {
                    starts.Add(node);
                }
            }
        }
        else
        {
            foreach (var id in pushFrom)
            {
                if (graph.Index.TryGetValue(id, out var node))
                {
                    starts.Add(node);
                }
            }

            foreach (var id in regroup)
            {
                if (graph.Index.TryGetValue(id, out var node))
                {
                    starts.Add(graph.Out(node));
                }
            }
        }

        var order = graph.Order(graph.Reach(starts)) ?? throw Cycle();
        var incoming = new Dictionary<string, List<GanttDependency>>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            if (!incoming.TryGetValue(dependency.SuccessorId, out var list))
            {
                list = [];
                incoming[dependency.SuccessorId] = list;
            }

            list.Add(dependency);
        }

        var started = new bool[graph.NodeCount];
        foreach (var node in starts)
        {
            started[node] = true;
        }

        var dirty = new bool[graph.NodeCount];
        foreach (var node in order)
        {
            if (!started[node] && !dirty[node])
            {
                continue;
            }

            var changed = node >= count
                ? Aggregate(graph.Ids[node - count])
                : graph.IsGroup[node] || (!Patching && Place(graph.Ids[node], incoming));
            foreach (var next in graph.Next(node))
            {
                if (started[node] || changed || ((node >= count) && (next >= count)))
                {
                    dirty[next] = true;
                }
            }
        }

        pushFrom.Clear();
        regroup.Clear();
        pushAll = false;
        CheckWritten();
    }

    public GanttSnapshot Build(long version)
    {
        var ordered = ImmutableArray.CreateBuilder<GanttTask>(tasks.Count);
        var stack = new Stack<string>();
        for (var i = roots.Count - 1; i >= 0; i--)
        {
            stack.Push(roots[i]);
        }

        while (stack.Count > 0)
        {
            var id = stack.Pop();
            ordered.Add(tasks[id]);
            if (children.TryGetValue(id, out var list))
            {
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    stack.Push(list[i]);
                }
            }
        }

        return new GanttSnapshot(version, ordered.MoveToImmutable(), [.. dependencies], [.. resources], Calendars, statusDate);
    }

    private static GanttTask Normalize(GanttTask task) => task.Assignments.IsDefault ? task with { Assignments = [] } : task;

    private static GanttCalendar Normalize(GanttCalendar value) => CalendarRules.Normalize(value);

    private static bool IsFinishBound(GanttDependencyType type) => type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish;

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
            for (var id = resource.Id; (id is not null) && !done.Contains(id); id = planned.TryGetValue(id, out var parentId) ? parentId : resourceById[id].ParentId)
            {
                if (!planned.ContainsKey(id) && !resourceById.ContainsKey(id))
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

    private int PositionOf(string id)
    {
        if (resourcePositions is null)
        {
            resourcePositions = new Dictionary<string, int>(resources.Count, StringComparer.Ordinal);
            for (var i = 0; i < resources.Count; i++)
            {
                resourcePositions[resources[i].Id] = i;
            }
        }

        return resourcePositions[id];
    }

    private static GanttException MilestoneParent(string id) => new($"The milestone '{id}' cannot have children.");

    private static GanttException GroupSuccessor(string id) => new($"The group '{id}' can follow only finish-to-start and start-to-start dependencies.");

    private static GanttException GroupValues(string id) => new($"The dates and progress of the group '{id}' come from its children.");

    private static GanttException GroupConstraint(string id) => new($"The group '{id}' cannot take a constraint.");

    private static GanttException FinishBeforeStart(string id) => new($"The task '{id}' would finish before it starts.");

    private static GanttException Cycle() => new("The dependencies would make a cycle.");

    private static GanttException MissingDependency(GanttDependencyKey key) => new($"There is no dependency from '{key.PredecessorId}' to '{key.SuccessorId}'.");

    private static GanttException MissingResource(string id) => new($"The resource '{id}' does not exist.");

    private List<string> ChildrenOf(string? parentId)
    {
        if (parentId is null)
        {
            return roots;
        }

        if (!children.TryGetValue(parentId, out var list))
        {
            list = [];
            children[parentId] = list;
        }

        return list;
    }

    private GanttTask Require(string id) => tasks.TryGetValue(id, out var task) ? task : throw new GanttException($"The task '{id}' does not exist.");

    private DateTime StartOfTask(GanttTask task) => task.Kind == GanttTaskKind.Milestone ? WorkOf(task).Snap(task.Start, TimeSide.Start) : task.Start;

    private WorkCalendar WorkOf(GanttTask task) => Calendars.WorkOf(task, IsGroup(task.Id), resourceById);

    private WorkCalendar LagWorkOf(GanttTask task) => IsGroup(task.Id) ? Work : Calendars.Of(task.CalendarId);

    private bool IsRecounted(GanttTask task) => (task.Mode != GanttTaskMode.Manual) && (task.Kind == GanttTaskKind.Task) && !IsGroup(task.Id);

    private void Recount(GanttTask task, WorkCalendar before)
    {
        if (Patching)
        {
            return;
        }

        var after = WorkOf(task);
        if (before.SameSchedule(after))
        {
            return;
        }

        pushFrom.Add(task.Id);
        if (!IsRecounted(task))
        {
            return;
        }

        var duration = before.Days(task.Start, task.Finish);
        if (!(duration > 0))
        {
            return;
        }

        var start = after.Snap(task.Start, TimeSide.Start);
        var finish = ScheduleRules.FinishFrom(after, start, duration);
        if ((start != task.Start) || (finish != task.Finish))
        {
            tasks[task.Id] = task with { Start = start, Finish = finish };
            Changes.Tasks.MarkUpdated(task.Id, GanttChangeParts.Dates);
        }
    }

    private GanttTask RequireLeaf(string id)
    {
        var task = Require(id);
        return IsGroup(id) ? throw GroupValues(id) : task;
    }

    private static int PositionOf(List<string> siblings, string? beforeId)
    {
        if (beforeId is null)
        {
            return siblings.Count;
        }

        var index = siblings.IndexOf(beforeId);
        return index >= 0 ? index : throw new GanttException($"The task '{beforeId}' is not a sibling of the new task.");
    }

    public bool IsDescendant(string id, string ancestorId)
    {
        var current = tasks.GetValueOrDefault(id)?.ParentId;
        var steps = 0;
        while ((current is not null) && (steps++ <= tasks.Count))
        {
            if (String.Equals(current, ancestorId, StringComparison.Ordinal))
            {
                return true;
            }

            current = tasks.GetValueOrDefault(current)?.ParentId;
        }

        return false;
    }

    private List<string> DescendantsOf(string id)
    {
        var result = new List<string>();
        var stack = new Stack<string>();
        stack.Push(id);
        while (stack.Count > 0)
        {
            if (!children.TryGetValue(stack.Pop(), out var list))
            {
                continue;
            }

            for (var i = list.Count - 1; i >= 0; i--)
            {
                result.Add(list[i]);
                stack.Push(list[i]);
            }
        }

        return result;
    }

    private void Shift(string id, Func<WorkCalendar, GanttTask, DateTime> start, bool none)
    {
        Require(id);
        Changes.Targets.Add(id);
        if (none)
        {
            return;
        }

        foreach (var leafId in LeavesOf(id))
        {
            var leaf = tasks[leafId];
            var work = WorkOf(leaf);
            var (newStart, finish) = ScheduleRules.MoveTo(work, leaf, start(work, leaf));
            WriteTask(leaf, leaf with { Start = newStart, Finish = finish }, false);
        }
    }

    private IEnumerable<string> LeavesOf(string id) => IsGroup(id) ? DescendantsOf(id).Where(x => !IsGroup(x)) : [id];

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
            if (!resourceById.ContainsKey(resourceId))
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
        if (String.Equals(predecessor.Id, successor.Id, StringComparison.Ordinal))
        {
            throw new GanttException($"The task '{predecessor.Id}' cannot depend on itself.");
        }

        if (IsDescendant(successor.Id, predecessor.Id) || IsDescendant(predecessor.Id, successor.Id))
        {
            throw new GanttException($"The tasks '{predecessor.Id}' and '{successor.Id}' are an ancestor and a descendant.");
        }

        if (!Enum.IsDefined(dependency.Type) || !Enum.IsDefined(dependency.Lag.Unit))
        {
            throw new GanttException($"The type or lag unit of the dependency from '{predecessor.Id}' to '{successor.Id}' is not defined.");
        }

        var limit = Dates.MaxLagOf(dependency.Lag.Unit);
        if (!(Math.Abs(dependency.Lag.Value) <= limit))
        {
            throw new GanttException($"The lag {dependency.Lag.Value} is out of the range from {-limit} to {limit}.");
        }

        if (IsGroup(successor.Id) && IsFinishBound(dependency.Type))
        {
            throw GroupSuccessor(successor.Id);
        }
    }

    private void CheckFamily()
    {
        foreach (var dependency in dependencies)
        {
            if (IsDescendant(dependency.SuccessorId, dependency.PredecessorId) || IsDescendant(dependency.PredecessorId, dependency.SuccessorId))
            {
                throw new GanttException($"The tasks '{dependency.PredecessorId}' and '{dependency.SuccessorId}' would be an ancestor and a descendant.");
            }

            if (IsGroup(dependency.SuccessorId) && IsFinishBound(dependency.Type))
            {
                throw GroupSuccessor(dependency.SuccessorId);
            }
        }

        if (new ScheduleGraph(tasks, children, dependencies).HasCycle())
        {
            throw Cycle();
        }
    }

    private bool Relocate(string id, string? parentId, string? beforeId, bool check = true)
    {
        var task = Require(id);
        if (parentId is not null)
        {
            var parent = Require(parentId);
            if (String.Equals(parentId, id, StringComparison.Ordinal) || IsDescendant(parentId, id))
            {
                throw new GanttException($"The task '{id}' cannot be moved under itself.");
            }

            if (parent.Kind == GanttTaskKind.Milestone)
            {
                throw MilestoneParent(parentId);
            }
        }

        var oldParent = task.ParentId;
        var oldSiblings = ChildrenOf(oldParent);
        var oldIndex = oldSiblings.IndexOf(id);
        oldSiblings.RemoveAt(oldIndex);
        var newSiblings = ChildrenOf(parentId);
        var index = beforeId is null ? newSiblings.Count : newSiblings.IndexOf(beforeId);
        if (index < 0)
        {
            oldSiblings.Insert(oldIndex, id);
            throw new GanttException($"The task '{beforeId}' is not a child of the new parent.");
        }

        var sameParent = String.Equals(oldParent, parentId, StringComparison.Ordinal);
        if (sameParent && (index == oldIndex))
        {
            oldSiblings.Insert(oldIndex, id);
            return false;
        }

        newSiblings.Insert(index, id);
        if (sameParent)
        {
            return true;
        }

        tasks[id] = task with { ParentId = parentId };
        if (!check)
        {
            return true;
        }

        try
        {
            CheckFamily();
        }
        catch (GanttException)
        {
            newSiblings.RemoveAt(index);
            oldSiblings.Insert(oldIndex, id);
            tasks[id] = task;
            throw;
        }

        MarkParentChange(id, oldParent);
        return true;
    }

    private void MarkParentChange(string id, string? oldParent)
    {
        pushFrom.Add(id);
        if (oldParent is not null)
        {
            regroup.Add(oldParent);
        }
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

        if ((parts & GanttChangeParts.Dates) != GanttChangeParts.None)
        {
            Remember(original, updated);
        }

        tasks[updated.Id] = updated;
        Changes.Tasks.MarkUpdated(updated.Id, parts);
        pushFrom.Add(updated.Id);
    }

    private void Remember(GanttTask original, GanttTask updated) =>
        written[updated.Id] = (written.TryGetValue(updated.Id, out var entry) ? entry.Original : original, updated);

    private void CheckWritten()
    {
        foreach (var (id, (original, updated)) in written)
        {
            if (!tasks.TryGetValue(id, out var task))
            {
                continue;
            }

            var startMoved = (updated.Start != original.Start) && (task.Start != updated.Start);
            var finishMoved = (updated.Finish != original.Finish) && (task.Finish != updated.Finish);
            var reason = updated.Constraint?.Type switch
            {
                GanttConstraintType.MustStartOn when startMoved => GanttReasonKind.FixedByConstraint,
                GanttConstraintType.MustFinishOn when finishMoved => GanttReasonKind.FixedByConstraint,
                _ when startMoved && compacted.Contains(id) => GanttReasonKind.FixedByMode,
                _ => (GanttReasonKind?)null
            };
            if (reason is { } kind)
            {
                throw new GanttException($"The task '{id}' cannot be moved because of its {(kind == GanttReasonKind.FixedByMode ? "mode" : "constraint")}.") { Reason = new GanttReason(kind) };
            }
        }

        written.Clear();
        compacted.Clear();
    }

    private bool Place(string id, Dictionary<string, List<GanttDependency>> incoming)
    {
        var task = tasks[id];
        if (!ConstraintRules.IsMoving(task))
        {
            return false;
        }

        var work = WorkOf(task);
        var lagWork = LagWorkOf(task);
        DateTime? startBound = null;
        DateTime? finishBound = null;
        for (var current = id; current is not null; current = tasks[current].ParentId)
        {
            if (!incoming.TryGetValue(current, out var list))
            {
                continue;
            }

            foreach (var dependency in list)
            {
                var predecessor = tasks[dependency.PredecessorId];
                var (end, bound) = ScheduleRules.Bound(lagWork, work, dependency, predecessor, task);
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
                compacted.Add(id);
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
        tasks[id] = task with { Start = start, Finish = finish };
        Changes.Tasks.MarkUpdated(id, GanttChangeParts.Dates);
        pushed.Add(id);
        return true;
    }

    private bool Aggregate(string id)
    {
        var group = tasks[id];
        DateTime? start = null;
        DateTime? finish = null;
        var leaves = new List<(double Duration, int Progress)>();
        foreach (var leafId in LeavesOf(id))
        {
            var leaf = tasks[leafId];
            start = (start is { } earliest) && (earliest <= leaf.Start) ? earliest : leaf.Start;
            finish = (finish is { } latest) && (latest >= leaf.Finish) ? latest : leaf.Finish;
            leaves.Add((ScheduleRules.Duration(WorkOf(leaf), leaf), leaf.Progress));
        }

        if ((start is not { } first) || (finish is not { } last))
        {
            return false;
        }

        var progress = ScheduleRules.Progress(leaves);
        var parts = GanttChangeParts.None;
        if ((first != group.Start) || (last != group.Finish))
        {
            parts |= GanttChangeParts.Dates;
        }

        if (progress != group.Progress)
        {
            parts |= GanttChangeParts.Progress;
        }

        if (parts != GanttChangeParts.None)
        {
            tasks[id] = group with { Start = first, Finish = last, Progress = progress };
            Changes.Tasks.MarkUpdated(id, parts);
        }

        return parts != GanttChangeParts.None;
    }
}
