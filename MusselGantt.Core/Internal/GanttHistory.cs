namespace MusselGantt.Internal;

using System.Text.Json.Serialization.Metadata;

internal sealed record HistoryStep(GanttSnapshot Before, GanttSnapshot After, ChangeSet Changes);

internal sealed class GanttHistory
{
    private readonly List<HistoryStep> undo = [];

    private readonly List<HistoryStep> redo = [];

    public int Limit { get; set => field = Trim(value); } = 100;

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }

    public void Add(GanttSnapshot before, GanttSnapshot after, ChangeSet changes, GanttHistoryMode mode, JsonTypeInfo? dataType)
    {
        switch (mode)
        {
            case GanttHistoryMode.Skip:
                Rebase(before, after, changes, dataType);
                break;
            case GanttHistoryMode.Merge when (undo.Count > 0) && (redo.Count == 0):
                var last = undo[^1];
                var merged = last.Changes.Copy();
                merged.Merge(changes);
                undo[^1] = new HistoryStep(last.Before, after, merged);
                break;
            default:
                redo.Clear();
                undo.Add(new HistoryStep(before, after, changes));
                Trim(Limit);
                break;
        }
    }

    public void Rename(Func<GanttSnapshot, GanttSnapshot?> snapshot, Func<ChangeSet, ChangeSet> changes)
    {
        var renamed = new Dictionary<GanttSnapshot, GanttSnapshot?>(ReferenceEqualityComparer.Instance);
        var undoSteps = RenameSteps(undo);
        var redoSteps = RenameSteps(redo);
        if ((undoSteps is null) || (redoSteps is null))
        {
            Clear();
            return;
        }

        undo.Clear();
        undo.AddRange(undoSteps);
        redo.Clear();
        redo.AddRange(redoSteps);

        List<HistoryStep>? RenameSteps(List<HistoryStep> steps)
        {
            var result = new List<HistoryStep>(steps.Count);
            foreach (var step in steps)
            {
                if ((Map(step.Before) is not { } before) || (Map(step.After) is not { } after))
                {
                    return null;
                }

                result.Add(new HistoryStep(before, after, changes(step.Changes)));
            }

            return result;
        }

        GanttSnapshot? Map(GanttSnapshot source)
        {
            if (!renamed.TryGetValue(source, out var result))
            {
                result = snapshot(source);
                renamed[source] = result;
            }

            return result;
        }
    }

    public HistoryStep Undo()
    {
        var step = undo[^1];
        undo.RemoveAt(undo.Count - 1);
        redo.Add(step);
        return step;
    }

    public HistoryStep Redo()
    {
        var step = redo[^1];
        redo.RemoveAt(redo.Count - 1);
        undo.Add(step);
        Trim(Limit);
        return step;
    }

    private static GanttSnapshot Apply(GanttSnapshot target, GanttSnapshot before, GanttSnapshot after, ChangeSet changes, JsonTypeInfo? dataType)
    {
        var editor = new SnapshotEditor(target, dataType) { Patching = true };
        ApplyResources(editor, before, after, changes);
        Try(() => editor.DeleteTasks([.. changes.Tasks.Deleted.Where(x => editor.Find(x) is not null)]));
        var added = changes.Tasks.Added.ToHashSet(StringComparer.Ordinal);
        foreach (var task in after.Tasks)
        {
            if (added.Contains(task.Id) && (editor.Find(task.Id) is null) && ((task.ParentId is null) || (editor.Find(task.ParentId) is not null)))
            {
                Try(() => editor.AddTask(task with { Assignments = [.. task.Assignments.Where(x => editor.HasResource(x.ResourceId))] }, NextSibling(after, task, editor)));
            }
        }

        foreach (var (id, parts) in changes.Tasks.Updated)
        {
            if ((editor.Find(id) is null) || (before.Find(id) is not { } from) || (after.Find(id) is not { } to))
            {
                continue;
            }

            if ((parts & (GanttChangeParts.Parent | GanttChangeParts.Order)) != GanttChangeParts.None)
            {
                var parentId = String.Equals(from.ParentId, to.ParentId, StringComparison.Ordinal) ? editor.Find(id)!.ParentId : to.ParentId;
                Try(() => editor.MoveTask(id, parentId, NextSibling(after, to with { ParentId = parentId }, editor)));
            }

            var current = editor.Find(id)!;
            var group = editor.IsGroup(id);
            var patched = current with
            {
                Name = Pick(from.Name, to.Name, current.Name),
                Kind = Pick(from.Kind, to.Kind, current.Kind),
                Start = group ? current.Start : Pick(from.Start, to.Start, current.Start),
                Finish = group ? current.Finish : Pick(from.Finish, to.Finish, current.Finish),
                Deadline = Pick(from.Deadline, to.Deadline, current.Deadline),
                Progress = group ? current.Progress : Pick(from.Progress, to.Progress, current.Progress),
                Mode = Pick(from.Mode, to.Mode, current.Mode),
                Constraint = Pick(from.Constraint, to.Constraint, current.Constraint),
                Notes = Pick(from.Notes, to.Notes, current.Notes),
                Color = Pick(from.Color, to.Color, current.Color),
                Assignments = SnapshotContent.SameAssignments(from.Assignments, to.Assignments) ? current.Assignments : [.. to.Assignments.Where(x => editor.HasResource(x.ResourceId))],
                CalendarId = group ? current.CalendarId : Pick(from.CalendarId, to.CalendarId, current.CalendarId),
                IgnoreResourceCalendars = group ? current.IgnoreResourceCalendars : Pick(from.IgnoreResourceCalendars, to.IgnoreResourceCalendars, current.IgnoreResourceCalendars),
                Data = SnapshotContent.SameData(from.Data, to.Data) ? current.Data : to.Data
            };
            if (!SnapshotContent.Same(patched, current))
            {
                Try(() => editor.ReplaceTask(patched));
            }
        }

        ApplyDependencies(editor, before, after, changes);
        if (changes.CalendarChanged)
        {
            Try(() => ApplyCalendars(editor, before, after));
        }

        if (changes.StatusDateChanged)
        {
            editor.SetStatusDate(after.StatusDate);
        }

        try
        {
            editor.Complete();
        }
        catch (GanttException)
        {
            return target;
        }

        return editor.Changes.HasChanges ? editor.Build(target.Version) : target;
    }

    private static void ApplyCalendars(SnapshotEditor editor, GanttSnapshot before, GanttSnapshot after)
    {
        var list = editor.Calendars.List.ToList();
        for (var i = 0; i < after.Calendars.Length; i++)
        {
            var calendar = after.Calendars[i];
            if ((before.FindCalendar(calendar.Id) is { } from) && SnapshotContent.Same(from, calendar))
            {
                continue;
            }

            var index = list.FindIndex(x => String.Equals(x.Id, calendar.Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                list[index] = calendar;
                continue;
            }

            var nextId = after.Calendars.Skip(i + 1).Select(static x => x.Id).FirstOrDefault(id => list.Exists(x => String.Equals(x.Id, id, StringComparison.Ordinal)));
            list.Insert(nextId is null ? list.Count : list.FindIndex(x => String.Equals(x.Id, nextId, StringComparison.Ordinal)), calendar);
        }

        var projectId = String.Equals(before.Calendar.Id, after.Calendar.Id, StringComparison.Ordinal) ? editor.Calendars.ProjectId : after.Calendar.Id;
        var removed = list.Where(x => (before.FindCalendar(x.Id) is not null) && (after.FindCalendar(x.Id) is null) && !String.Equals(x.Id, projectId, StringComparison.Ordinal)).Select(static x => x.Id).ToHashSet(StringComparer.Ordinal);
        removed.ExceptWith([.. list.Where(x => !removed.Contains(x.Id)).Select(static x => x.BaseCalendarId).OfType<string>()]);
        list.RemoveAll(x => removed.Contains(x.Id));
        editor.SetCalendars(list, projectId);
    }

    private static void ApplyResources(SnapshotEditor editor, GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        Try(() => editor.DeleteResources([.. changes.Resources.Deleted.Where(editor.HasResource)]));
        var added = changes.Resources.Added.ToHashSet(StringComparer.Ordinal);
        var adopting = new List<GanttResource>();
        for (var i = 0; i < after.Resources.Length; i++)
        {
            var resource = after.Resources[i];
            if (!added.Contains(resource.Id) || editor.HasResource(resource.Id))
            {
                continue;
            }

            var beforeId = after.Resources.Skip(i + 1).Select(static x => x.Id).FirstOrDefault(editor.HasResource);
            Try(() => editor.AddResource(resource with { ParentId = null }, beforeId));
            if (resource.ParentId is not null)
            {
                adopting.Add(resource);
            }
        }

        var patched = new List<GanttResource>();
        foreach (var resource in adopting)
        {
            if (editor.FindResource(resource.Id) is { } current)
            {
                patched.Add(current with { ParentId = resource.ParentId });
            }
        }

        foreach (var id in changes.Resources.Updated.Keys)
        {
            if ((before.FindResource(id) is { } from) && (after.FindResource(id) is { } to) && (editor.FindResource(id) is { } current))
            {
                patched.Add(current with
                {
                    Name = Pick(from.Name, to.Name, current.Name),
                    Color = Pick(from.Color, to.Color, current.Color),
                    CalendarId = Pick(from.CalendarId, to.CalendarId, current.CalendarId),
                    MaxUnits = Pick(from.MaxUnits, to.MaxUnits, current.MaxUnits),
                    ParentId = Pick(from.ParentId, to.ParentId, current.ParentId)
                });
            }
        }

        if (patched.Count == 0)
        {
            return;
        }

        try
        {
            editor.ReplaceResources(patched);
        }
        catch (GanttException)
        {
            foreach (var resource in patched)
            {
                Try(() => editor.ReplaceResource(resource));
            }
        }
    }

    private static void ApplyDependencies(SnapshotEditor editor, GanttSnapshot before, GanttSnapshot after, ChangeSet changes)
    {
        foreach (var key in changes.Dependencies.Deleted)
        {
            if (editor.FindDependency(key) is not null)
            {
                Try(() => editor.RemoveDependency(key));
            }
        }

        foreach (var key in changes.Dependencies.Added)
        {
            if ((after.FindDependency(key.PredecessorId, key.SuccessorId) is { } dependency) && (editor.FindDependency(key) is null))
            {
                Try(() => editor.AddDependency(dependency));
            }
        }

        foreach (var key in changes.Dependencies.Updated.Keys)
        {
            if ((editor.FindDependency(key) is { } current) &&
                (before.FindDependency(key.PredecessorId, key.SuccessorId) is { } from) &&
                (after.FindDependency(key.PredecessorId, key.SuccessorId) is { } to))
            {
                var patched = current with
                {
                    Type = Pick(from.Type, to.Type, current.Type),
                    Lag = Pick(from.Lag, to.Lag, current.Lag)
                };
                Try(() => editor.ReplaceDependency(patched));
            }
        }
    }

    private static string? NextSibling(GanttSnapshot after, GanttTask task, SnapshotEditor editor)
    {
        var siblings = task.ParentId is { } parentId ? after.GetChildren(parentId) : after.TopLevel;
        var current = editor.ChildIds(task.ParentId);
        var found = false;
        foreach (var sibling in siblings)
        {
            if (String.Equals(sibling.Id, task.Id, StringComparison.Ordinal))
            {
                found = true;
                continue;
            }

            if (found && current.Contains(sibling.Id, StringComparer.Ordinal))
            {
                return sibling.Id;
            }
        }

        return null;
    }

    private static T Pick<T>(T from, T to, T current) => EqualityComparer<T>.Default.Equals(from, to) ? current : to;

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (GanttException)
        {
        }
    }

    private void Rebase(GanttSnapshot before, GanttSnapshot after, ChangeSet changes, JsonTypeInfo? dataType)
    {
        var rebased = new Dictionary<GanttSnapshot, GanttSnapshot>(ReferenceEqualityComparer.Instance) { [before] = after };
        RebaseSteps(undo);
        RebaseSteps(redo);

        void RebaseSteps(List<HistoryStep> steps)
        {
            for (var i = steps.Count - 1; i >= 0; i--)
            {
                var step = steps[i];
                var stepBefore = Map(step.Before);
                var stepAfter = Map(step.After);
                if (SnapshotContent.Same(stepBefore, stepAfter))
                {
                    steps.RemoveAt(i);
                }
                else
                {
                    steps[i] = step with { Before = stepBefore, After = stepAfter };
                }
            }
        }

        GanttSnapshot Map(GanttSnapshot snapshot)
        {
            if (!rebased.TryGetValue(snapshot, out var result))
            {
                result = Apply(snapshot, before, after, changes, dataType);
                rebased[snapshot] = result;
            }

            return result;
        }
    }

    private int Trim(int limit)
    {
        var count = Math.Max(limit, 0);
        if (undo.Count > count)
        {
            undo.RemoveRange(0, undo.Count - count);
        }

        return limit;
    }
}
