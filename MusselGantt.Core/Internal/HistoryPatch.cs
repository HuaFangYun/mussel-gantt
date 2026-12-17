namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Text.Json.Serialization.Metadata;

internal sealed class HistoryPatch(HistoryStep step, GanttSnapshot source, bool undo, JsonTypeInfo? dataType)
{
    private readonly SnapshotEditor editor = new(source, dataType) { Patching = true };

    private readonly HistorySide from = undo ? step.After : step.Before;

    private readonly HistorySide to = undo ? step.Before : step.After;

    private readonly HashSet<string> waiting = new(StringComparer.Ordinal);

    private IEnumerable<(GanttTask Current, TaskState From, TaskState To)> Updates
    {
        get
        {
            foreach (var (was, now, _) in Sides(step.Tasks))
            {
                if ((was is not null) && (now is not null) && (source.Find(was.Task.Id) is { } current))
                {
                    yield return (current, was, now);
                }
            }
        }
    }

    private bool IsStatusDateChanged => (from.StatusDate != to.StatusDate) && (source.StatusDate == from.StatusDate);

    public bool HasEffect() => IsCertain() || (Run() is not null);

    public GanttPreview? Run()
    {
        PlaceResources();
        WriteResources();
        WriteCalendars();
        RemoveDependencies();
        ReplaceDependencies(false);
        WriteTasks(Updates.Where(static x => (x.Current.Kind == GanttTaskKind.Milestone) && (x.To.Task.Kind == GanttTaskKind.Task)));
        AddTasks();
        MoveTasks();
        editor.DeleteTasks([.. Sides(step.Tasks).Where(static x => x.To is null).Select(static x => x.From!.Task.Id).Where(x => editor.Find(x) is not null)]);
        WriteTasks(Updates);
        ReplaceDependencies(true);
        AddDependencies();
        editor.DeleteResources([.. Sides(step.Resources).Where(static x => x.To is null).Select(static x => x.From!.Id).Where(editor.HasResource)]);
        if (IsStatusDateChanged)
        {
            editor.SetStatusDate(to.StatusDate);
        }

        editor.Complete();
        if (!editor.Changes.HasChanges)
        {
            return null;
        }

        var after = editor.Build(source.Version + 1);
        var changes = ChangeSet.Between(source, after, editor.Changes);
        changes.Targets.Clear();
        changes.Targets.UnionWith(step.Targets);
        return changes.HasChanges ? new GanttPreview(source, after, changes, 0) : null;
    }

    private static bool Is(string? x, string? y) => String.Equals(x, y, StringComparison.Ordinal);

    private static T Pick<T>(T was, T now, T current) => EqualityComparer<T>.Default.Equals(current, was) ? now : current;

    private static GanttTask Patched(GanttTask current, GanttTask was, GanttTask now) => current with
    {
        Name = Pick(was.Name, now.Name, current.Name),
        Kind = Pick(was.Kind, now.Kind, current.Kind),
        Start = Pick(was.Start, now.Start, current.Start),
        Finish = Pick(was.Finish, now.Finish, current.Finish),
        Deadline = Pick(was.Deadline, now.Deadline, current.Deadline),
        Progress = Pick(was.Progress, now.Progress, current.Progress),
        Mode = Pick(was.Mode, now.Mode, current.Mode),
        Constraint = Pick(was.Constraint, now.Constraint, current.Constraint),
        Notes = Pick(was.Notes, now.Notes, current.Notes),
        Color = Pick(was.Color, now.Color, current.Color),
        Assignments = SnapshotContent.SameAssignments(current.Assignments, was.Assignments) ? now.Assignments : current.Assignments,
        CalendarId = Pick(was.CalendarId, now.CalendarId, current.CalendarId),
        IgnoreResourceCalendars = Pick(was.IgnoreResourceCalendars, now.IgnoreResourceCalendars, current.IgnoreResourceCalendars),
        Data = SnapshotContent.SameData(current.Data, was.Data) ? now.Data : current.Data
    };

    private static GanttDependency Patched(GanttDependency current, GanttDependency was, GanttDependency now)
    {
        var patched = current with { Type = Pick(was.Type, now.Type, current.Type), Lag = Pick(was.Lag, now.Lag, current.Lag) };
        return SnapshotContent.Same(patched, now) ? now : patched;
    }

    private static IEnumerable<TaskState> Ordered(IEnumerable<TaskState> states) =>
        states.OrderBy(static x => x.Level).ThenByDescending(static x => x.Position);

    private static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (GanttException)
        {
            return false;
        }
    }

    private IEnumerable<(T? From, T? To, bool Moved)> Sides<T>(ImmutableArray<Change<T>> changes)
        where T : class =>
        changes.Select(x => undo ? (x.After, x.Before, x.Moved) : (x.Before, x.After, x.Moved));

    private bool IsCertain() =>
        IsStatusDateChanged ||
        Sides(step.Tasks).Any(x => x.To is null
            ? source.Contains(x.From!.Task.Id)
            : (x.From is null) && !source.Contains(x.To.Task.Id) && ((x.To.Task.ParentId is null) || source.HasChildren(x.To.Task.ParentId))) ||
        Updates.Any(x => IsCertain(x.Current, Patched(x.Current, x.From.Task, x.To.Task)));

    private bool IsCertain(GanttTask current, GanttTask patched)
    {
        if (source.HasChildren(current.Id))
        {
            patched = patched with { Kind = current.Kind, Start = current.Start, Finish = current.Finish, Progress = current.Progress };
        }

        return !SnapshotContent.Same(patched with { Assignments = current.Assignments }, current) &&
            (patched.Finish >= patched.Start) &&
            ((patched.Kind != GanttTaskKind.Milestone) || (patched.Start == patched.Finish));
    }

    private void PlaceResources()
    {
        var placed = Sides(step.Resources)
            .Where(x => (x.To is not null) && (x.From is null ? !editor.HasResource(x.To.Id) : x.Moved && editor.HasResource(x.To.Id)))
            .Select(static x => x.To!.Id)
            .ToHashSet(StringComparer.Ordinal);
        if (placed.Count == 0)
        {
            return;
        }

        string? next = null;
        foreach (var resource in to.Resources.Reverse())
        {
            if (placed.Contains(resource.Id))
            {
                if (editor.HasResource(resource.Id))
                {
                    editor.MoveResource(resource.Id, next);
                }
                else
                {
                    editor.AddResource(resource.ParentId is null ? resource : resource with { ParentId = null }, next);
                }
            }

            next = editor.HasResource(resource.Id) ? resource.Id : next;
        }
    }

    private void WriteResources()
    {
        var patched = new List<GanttResource>();
        foreach (var (was, now, _) in Sides(step.Resources))
        {
            if ((now is null) || (editor.FindResource(now.Id) is not { } current))
            {
                continue;
            }

            if (was is not null)
            {
                var resource = current with
                {
                    Name = Pick(was.Name, now.Name, current.Name),
                    Color = Pick(was.Color, now.Color, current.Color),
                    CalendarId = Pick(was.CalendarId, now.CalendarId, current.CalendarId),
                    MaxUnits = Pick(was.MaxUnits, now.MaxUnits, current.MaxUnits),
                    ParentId = Pick(was.ParentId, now.ParentId, current.ParentId)
                };
                patched.Add(SnapshotContent.Same(resource, now) ? now : resource);
            }
            else if (source.FindResource(now.Id) is null)
            {
                patched.Add(now);
            }
        }

        if (!Try(() => editor.ReplaceResources(patched)))
        {
            patched.ForEach(x => Try(() => editor.ReplaceResource(x)));
        }
    }

    private void WriteCalendars()
    {
        if (ReferenceEquals(from.Calendars, to.Calendars))
        {
            return;
        }

        if (ReferenceEquals(source.CalendarIndex, from.Calendars))
        {
            editor.SetCalendars(to.Calendars);
            return;
        }

        var list = source.Calendars
            .Select(x => (from.Calendars.Find(x.Id) is { } was) && (to.Calendars.Find(x.Id) is { } now) && SnapshotContent.Same(x, was) ? now : x)
            .ToList();
        var projectId = Pick(from.Calendars.ProjectId, to.Calendars.ProjectId, source.CalendarIndex.ProjectId);
        var returning = to.Calendars.List.Where(x => !from.Calendars.Contains(x.Id)).Select(static x => x.Id).ToHashSet(StringComparer.Ordinal);
        returning.Add(projectId);
        returning.UnionWith([.. list.Concat(to.Calendars.List.Where(x => returning.Contains(x.Id))).Select(static x => x.BaseCalendarId).OfType<string>()]);
        var position = 0;
        foreach (var calendar in to.Calendars.List)
        {
            var index = list.FindIndex(x => Is(x.Id, calendar.Id));
            if ((index < 0) && returning.Contains(calendar.Id))
            {
                index = position;
                list.Insert(index, calendar);
            }

            position = index < 0 ? position : index + 1;
        }

        var removed = from.Calendars.List.Where(x => !to.Calendars.Contains(x.Id) && !Is(x.Id, projectId)).Select(static x => x.Id).ToHashSet(StringComparer.Ordinal);
        removed.ExceptWith([.. list.Where(x => !removed.Contains(x.Id)).Select(static x => x.BaseCalendarId).OfType<string>()]);
        list.RemoveAll(x => removed.Contains(x.Id));
        Try(() => editor.SetCalendars(list, projectId));
    }

    private void RemoveDependencies()
    {
        foreach (var (was, _, _) in Sides(step.Links).Where(static x => (x.From is not null) && ((x.To is null) || x.Moved)))
        {
            if (editor.FindDependency(was!.Dependency.Key) is not null)
            {
                editor.RemoveDependency(was.Dependency.Key);
            }
        }
    }

    private void ReplaceDependencies(bool finishBound)
    {
        foreach (var (was, now, _) in Sides(step.Links))
        {
            if ((was is not null) && (now is not null) && (editor.FindDependency(now.Dependency.Key) is { } current))
            {
                var patched = Patched(current, was.Dependency, now.Dependency);
                if (SnapshotEditor.IsFinishBound(patched.Type) == finishBound)
                {
                    Try(() => editor.ReplaceDependency(patched));
                }
            }
        }
    }

    private void AddDependencies()
    {
        foreach (var (was, now, moved) in Sides(step.Links))
        {
            if ((now is null) || ((was is not null) && !moved) || (editor.Find(now.Dependency.PredecessorId) is null) || (editor.Find(now.Dependency.SuccessorId) is null))
            {
                continue;
            }

            var current = source.FindDependency(now.Dependency.PredecessorId, now.Dependency.SuccessorId);
            if ((was is null) == (current is null))
            {
                Try(() => editor.AddDependency(current is null ? now.Dependency : Patched(current, was!.Dependency, now.Dependency), now.Order));
            }
        }
    }

    private void AddTasks()
    {
        waiting.UnionWith(Moves().Select(static x => x.Task.Id));
        var returning = Sides(step.Tasks).Where(x => (x.From is null) && !source.Contains(x.To!.Task.Id)).Select(static x => x.To!);
        foreach (var state in Ordered(returning))
        {
            if ((state.Task.ParentId is null) || (editor.Find(state.Task.ParentId) is not null))
            {
                Try(() => editor.AddTask(Assigned(state.Task), FollowerOf(state)));
            }
        }
    }

    private void MoveTasks()
    {
        TaskState[] moves = [.. Ordered(Moves())];
        if (Try(() => editor.MoveTasks(moves.Select(Placed))))
        {
            return;
        }

        waiting.UnionWith(moves.Select(static x => x.Task.Id));
        foreach (var move in moves)
        {
            Try(() => editor.MoveTasks([Placed(move)]));
        }

        (string Id, string? ParentId, string? BeforeId) Placed(TaskState state)
        {
            waiting.Remove(state.Task.Id);
            return (state.Task.Id, state.Task.ParentId, FollowerOf(state));
        }
    }

    private IEnumerable<TaskState> Moves() =>
        Sides(step.Tasks)
            .Where(x => x.Moved && (x.From is not null) && (x.To is not null) && (source.Find(x.To.Task.Id) is { } current) && Is(current.ParentId, x.From.Task.ParentId))
            .Select(static x => x.To!);

    private string? FollowerOf(TaskState state)
    {
        var siblings = state.Siblings;
        for (var i = state.Position; i < siblings.Count; i++)
        {
            if ((to.Numbers.IdOf(siblings[i]) is { } id) && !waiting.Contains(id) && (editor.Find(id) is { } sibling) && Is(sibling.ParentId, state.Task.ParentId))
            {
                return id;
            }
        }

        return null;
    }

    private void WriteTasks(IEnumerable<(GanttTask Current, TaskState From, TaskState To)> updates)
    {
        foreach (var (current, was, state) in updates)
        {
            if (editor.Find(current.Id) is not { } placed)
            {
                continue;
            }

            var now = state.Task;
            var patched = Patched(current, was.Task, now) with { ParentId = placed.ParentId };
            if (editor.IsGroup(current.Id))
            {
                patched = patched with { Kind = GanttTaskKind.Task };
            }
            else if (source.HasChildren(current.Id))
            {
                patched = patched with { Kind = now.Kind, Start = now.Start, Finish = now.Finish, Progress = now.Progress };
            }

            patched = Assigned(patched);
            Try(() => editor.RestoreTask(SnapshotContent.Same(patched, now) ? now : patched));
        }
    }

    private GanttTask Assigned(GanttTask task) =>
        task.Assignments.All(x => editor.HasResource(x.ResourceId))
            ? task
            : task with { Assignments = [.. task.Assignments.Where(x => editor.HasResource(x.ResourceId))] };
}
