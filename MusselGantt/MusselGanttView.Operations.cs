namespace MusselGantt;

using System.Collections.Immutable;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const int NoDrop = -2;

    internal static readonly ScriptDrops NoDrops = new(string.Empty, [], []);

    [Parameter]
    public EventCallback<GanttTaskChangingEventArgs> TaskChanging { get; set; }

    [Parameter]
    public EventCallback<GanttTaskChangedEventArgs> TaskChanged { get; set; }

    [Parameter]
    public EventCallback<GanttTaskAddingEventArgs> TaskAdding { get; set; }

    [Parameter]
    public EventCallback<GanttTaskAddedEventArgs> TaskAdded { get; set; }

    [Parameter]
    public EventCallback<GanttConnectingEventArgs> Connecting { get; set; }

    [Parameter]
    public EventCallback<GanttConnectedEventArgs> Connected { get; set; }

    [Parameter]
    public EventCallback<GanttReconnectingEventArgs> Reconnecting { get; set; }

    [Parameter]
    public EventCallback<GanttReconnectedEventArgs> Reconnected { get; set; }

    [Parameter]
    public EventCallback<GanttDependencyCommittingEventArgs> DependencyCommitting { get; set; }

    [Parameter]
    public EventCallback<GanttDependencyCommittedEventArgs> DependencyCommitted { get; set; }

    internal Task<ScriptCommitResult> CommitTaskAsync(GanttOperation operation, string id, long value, bool calendarDays, long startVersion, int rejectionsSeen, GanttSelection? selection, int fromRow = -1, int toRow = -1, int stamp = -1)
    {
        IReadOnlyList<string> ids = [id];
        return CommitAsync(
            operation,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                if (operation != GanttOperation.Move)
                {
                    return PlanTask(operation, id, value, calendarDays, startVersion);
                }

                var roots = MovedRoots(id, Selection.TaskIds);
                ids = roots;
                var (refusal, assignments) = roots.Count == 1 ? Reassignment(id, fromRow, toRow, stamp) : (null, null);
                return refusal is null ? PlanMove(id, roots, value, calendarDays, startVersion, assignments) : Plan(refusal, static _ => { });
            },
            async changes =>
            {
                var args = new GanttTaskChangingEventArgs(operation, ids, changes);
                await TaskChanging.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskChanged.InvokeAsync(new GanttTaskChangedEventArgs(operation, ids, changes)));
    }

    internal async Task<ScriptCommitResult> CommitAddTaskAsync(long start, long finish, bool calendarDays, int rejectionsSeen, GanttSelection? selection)
    {
        GanttTask? task = null;
        var result = await CommitAsync(
            GanttOperation.AddTask,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                GanttReason? refusal = null;
                try
                {
                    task = NewTask(start, finish, calendarDays);
                }
                catch (GanttException ex) when (ex.Reason is not null)
                {
                    task = null;
                    refusal = ex.Reason;
                }

                return Plan(
                    refusal ?? (ReadOnly || ByResource || (task is null) ? Reason(GanttReasonKind.NotAllowed) : null),
                    editor => editor.AddTask(task!, null),
                    task?.Id,
                    Dates.Day(TimeAt(start)),
                    GanttOperation.AddTask);
            },
            async changes =>
            {
                var args = new GanttTaskAddingEventArgs(GanttOperation.AddTask, task!, null, changes);
                await TaskAdding.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskAdded.InvokeAsync(new GanttTaskAddedEventArgs(GanttOperation.AddTask, changes.After.Find(task!.Id) ?? task, null, changes))).ConfigureAwait(true);
        await SelectAddedAsync(result).ConfigureAwait(true);
        return result;
    }

    private async Task SelectAddedAsync(ScriptCommitResult result)
    {
        if (result.Accepted && (result.Id is { } id) && Gantt.Snapshot.Contains(id))
        {
            Prepare();
            await SetSelectionAsync(new GanttSelection { TaskIds = [id], ActiveTaskId = id, ActiveColumnId = NameColumnId() }).ConfigureAwait(true);
            await PushSelectionAsync().ConfigureAwait(true);
        }
    }

    internal Task<ScriptCommitResult> CommitConnectAsync(string predecessorId, string successorId, GanttDependencyType type, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        var dependency = new GanttDependency { PredecessorId = predecessorId, SuccessorId = successorId, Type = type };
        return CommitAsync(
            GanttOperation.Connect,
            rejectionsSeen,
            selection,
            true,
            () => Plan(CheckConnect(dependency, null, startVersion), editor => editor.AddDependency(dependency)),
            async changes =>
            {
                var args = new GanttConnectingEventArgs(dependency, changes);
                await Connecting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Connected.InvokeAsync(new GanttConnectedEventArgs(dependency, changes)));
    }

    internal Task<ScriptCommitResult> CommitReconnectAsync(GanttDependencyKey key, bool movesPredecessor, string taskId, GanttDependencyType type, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        GanttDependency? old = null;
        GanttDependency? replacement = null;
        return CommitAsync(
            GanttOperation.Reconnect,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                old = Gantt.Snapshot.FindDependency(key.PredecessorId, key.SuccessorId);
                replacement = old is null ? null : movesPredecessor ? old with { PredecessorId = taskId, Type = type } : old with { SuccessorId = taskId, Type = type };
                GanttReason? reason;
                if ((old is null) || stamps.DependencyChanged(key, startVersion))
                {
                    reason = Reason(GanttReasonKind.Changed);
                }
                else if (!Allows(movesPredecessor ? key.PredecessorId : key.SuccessorId, GanttTaskPermissions.Dependencies))
                {
                    reason = Reason(GanttReasonKind.NotAllowed);
                }
                else
                {
                    reason = CheckConnect(replacement!, key, Int64.MaxValue);
                }

                return Plan(reason, editor =>
                {
                    editor.RemoveDependency(key);
                    editor.AddDependency(replacement!);
                });
            },
            async changes =>
            {
                var args = new GanttReconnectingEventArgs(old!, replacement!, changes);
                await Reconnecting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => Reconnected.InvokeAsync(new GanttReconnectedEventArgs(old!, replacement!, changes)));
    }

    internal Task<ScriptCommitResult> CommitDependencyAsync(GanttDependencyKey key, GanttDependencyType type, string lag, int rejectionsSeen, GanttSelection? selection)
    {
        GanttDependency? old = null;
        GanttDependency? replacement = null;
        return CommitAsync(
            GanttOperation.EditDependency,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                old = Gantt.Snapshot.FindDependency(key.PredecessorId, key.SuccessorId);
                if (old is null)
                {
                    return Plan(Reason(GanttReasonKind.Changed), static _ => { });
                }

                if (!Allows(key.PredecessorId, GanttTaskPermissions.Dependencies) || !Allows(key.SuccessorId, GanttTaskPermissions.Dependencies))
                {
                    return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
                }

                var reason = TextFormats.ReadLag(lag, language, out var value);
                replacement = old with { Type = type, Lag = value };
                reason ??= (type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish) && Gantt.Snapshot.HasChildren(key.SuccessorId)
                    ? Reason(GanttReasonKind.GroupSuccessor)
                    : null;
                return Plan(reason, editor => editor.ReplaceDependency(replacement));
            },
            async changes =>
            {
                var args = new GanttDependencyCommittingEventArgs(old!, replacement!, changes);
                await DependencyCommitting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => DependencyCommitted.InvokeAsync(new GanttDependencyCommittedEventArgs(old!, replacement!, changes)));
    }

    internal ScriptTargets UnconnectableTargets(string fixedId, bool fixedIsPredecessor, GanttDependencyKey? replacing)
    {
        var current = Gantt.Snapshot;
        var targets = new Dictionary<string, string>(StringComparer.Ordinal);
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, kind) in DependencyRules.Unconnectable(current, fixedId, fixedIsPredecessor, replacing))
        {
            targets[id] = ScriptCalls.KindName(kind);
            numbers[id] = TextFormats.Number(current, id, Numbering);
        }

        foreach (var task in current.Tasks)
        {
            if (!targets.ContainsKey(task.Id) && ((PermissionsOf(task) & GanttTaskPermissions.Dependencies) == 0))
            {
                targets[task.Id] = ScriptCalls.KindName(GanttReasonKind.NotAllowed);
            }
        }

        return new ScriptTargets(targets, numbers);
    }

    internal ScriptMove MoveTargets(string id, GanttSelection? selection)
    {
        var current = Gantt.Snapshot;
        var roots = MovedRoots(id, Normalize(selection ?? Selection).TaskIds);
        if (roots.Count == 0)
        {
            return new ScriptMove(0, Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.Changed)).Message, []);
        }

        if (!roots.SelectMany(Family).All(x => Allows(x, GanttTaskPermissions.Dates)))
        {
            return new ScriptMove(roots.Count, Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.NotAllowed)).Message, []);
        }

        if (ByResource)
        {
            return new ScriptMove(roots.Count, null, []) { Ids = roots };
        }

        var rows = new List<ScriptRange>();
        foreach (var root in roots)
        {
            var first = layout.IndexOf(root);
            if (first < 0)
            {
                continue;
            }

            var row = current.RowOf(root);
            var end = row + current.SizeAt(row);
            var last = first;
            while ((last + 1 < layout.Count) && (layout[last + 1] >= 0) && (layout[last + 1] < end))
            {
                last++;
            }

            if ((rows.Count > 0) && (rows[^1].To == first - 1))
            {
                rows[^1] = rows[^1] with { To = last };
            }
            else
            {
                rows.Add(new ScriptRange(first, last));
            }
        }

        return new ScriptMove(roots.Count, null, rows);
    }

    internal ScriptDrops DropRows(string id, int row, int stamp)
    {
        var current = Gantt.Snapshot;
        if (!ByResource || ReadOnly || (stamp != rowStamp) || (row < 0) || (row >= layout.Count) || (current.Find(id) is not { } task) || !Holds(row, current.RowOf(id)) ||
            !Allows(id, GanttTaskPermissions.Dates | GanttTaskPermissions.Other))
        {
            return NoDrops;
        }

        var from = DropKey(row);
        var before = current.WorkOf(task);
        var works = new List<WorkCalendar>();
        var marks = new char[layout.Count];
        var calendars = new int[layout.Count];
        var known = new Dictionary<int, (char Mark, int Calendar)>();
        for (var index = 0; index < marks.Length; index++)
        {
            var key = DropKey(index);
            if (!known.TryGetValue(key, out var drop))
            {
                var droppable = (key != NoDrop) && (key != from) && ((key < 0) || !Assigned(task, current.Resources[key].Id));
                drop = (droppable ? '1' : '0', droppable && (Reassigned(current, task, from, key) is { } next) ? WorkIndex(works, before, current.WorkOf(task with { Assignments = next })) : -1);
                known[key] = drop;
            }

            marks[index] = drop.Mark;
            calendars[index] = drop.Calendar;
        }

        return new ScriptDrops(new string(marks), calendars, [.. works.Select(CalendarOf)]);
    }

    private static int WorkIndex(List<WorkCalendar> works, WorkCalendar before, WorkCalendar after)
    {
        if (ReferenceEquals(before, after))
        {
            return -1;
        }

        for (var i = 0; i < works.Count; i++)
        {
            if (ReferenceEquals(works[i], after))
            {
                return i;
            }
        }

        works.Add(after);
        return works.Count - 1;
    }

    private static bool Assigned(GanttTask task, string resourceId)
    {
        foreach (var assignment in task.Assignments)
        {
            if (String.Equals(assignment.ResourceId, resourceId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool Holds(int index, int taskRow)
    {
        if (layout[index] == taskRow)
        {
            return true;
        }

        foreach (var (row, _) in layout.LanesAt(index))
        {
            if (row == taskRow)
            {
                return true;
            }
        }

        return false;
    }

    private int DropKey(int index) => layout[index] is RowLayout.TotalRow or RowLayout.EmptyRow ? NoDrop : layout.ResourceAt(index);

    private (GanttReason? Refusal, ImmutableArray<GanttAssignment>? Assignments) Reassignment(string id, int fromRow, int toRow, int stamp)
    {
        var current = Gantt.Snapshot;
        if ((fromRow < 0) || (toRow < 0) || (fromRow == toRow))
        {
            return (null, null);
        }

        if (!ByResource || (stamp != rowStamp) || (fromRow >= layout.Count) || (toRow >= layout.Count) || (current.Find(id) is not { } task) || !Holds(fromRow, current.RowOf(id)))
        {
            return (Reason(GanttReasonKind.Changed), null);
        }

        var from = DropKey(fromRow);
        var to = DropKey(toRow);
        var toId = to >= 0 ? current.Resources[to].Id : null;
        if ((to == NoDrop) || (to == from) || ((toId is not null) && Assigned(task, toId)))
        {
            return (null, null);
        }

        if (!Allows(id, GanttTaskPermissions.Other))
        {
            return (Reason(GanttReasonKind.NotAllowed), null);
        }

        return Reassigned(current, task, from, to) is { } next ? (null, next) : (Reason(GanttReasonKind.Changed), null);
    }

    private static ImmutableArray<GanttAssignment>? Reassigned(GanttSnapshot current, GanttTask task, int from, int to)
    {
        var assignments = task.Assignments;
        var toId = to >= 0 ? current.Resources[to].Id : null;
        if (from < 0)
        {
            return assignments.Add(new GanttAssignment(toId!));
        }

        var fromId = current.Resources[from].Id;
        for (var i = 0; i < assignments.Length; i++)
        {
            if (String.Equals(assignments[i].ResourceId, fromId, StringComparison.Ordinal))
            {
                return toId is null ? assignments.RemoveAt(i) : assignments.SetItem(i, assignments[i] with { ResourceId = toId });
            }
        }

        return null;
    }

    private static void Reassign(SnapshotEditor editor, string id, ImmutableArray<GanttAssignment>? assignments)
    {
        if ((assignments is { } next) && (editor.Find(id) is { } task))
        {
            editor.ReplaceTask(task with { Assignments = next });
        }
    }

    private List<string> MovedRoots(string id, IReadOnlyList<string> selected)
    {
        if (!Gantt.Snapshot.Contains(id))
        {
            return [];
        }

        return selected.Contains(id, StringComparer.Ordinal) ? Roots(selected) : [id];
    }

    private CommitPlan PlanMove(string id, List<string> roots, long value, bool calendarDays, long startVersion, ImmutableArray<GanttAssignment>? assignments)
    {
        var current = Gantt.Snapshot;
        if (current.Find(id) is not { } grabbed)
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var family = roots.SelectMany(Family).ToList();
        if (!family.TrueForAll(x => Allows(x, GanttTaskPermissions.Dates)))
        {
            return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
        }

        if (family.Exists(x => stamps.DatesChanged(x, startVersion)))
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        if (Hourly)
        {
            return PlanTimeMove(current, grabbed, roots, MinuteAt(value), calendarDays, assignments);
        }

        var date = DateOnly.FromDayNumber((int)Math.Clamp(value, 0, DateOnly.MaxValue.DayNumber));
        var from = Dates.StartDay(grabbed);
        var days = date.DayNumber - from.DayNumber;
        var steps = WorkingDelta(current, from, date);
        return Plan(null, editor =>
        {
            foreach (var root in roots)
            {
                if (calendarDays)
                {
                    ShiftElapsed(editor, [current.Find(root)!, .. current.GetDescendants(root)], TimeSpan.FromDays(days));
                }
                else if (String.Equals(root, id, StringComparison.Ordinal) && !editor.IsGroup(root))
                {
                    var (start, finish) = ScheduleRules.MoveTo(current.WorkOf(grabbed), grabbed, Dates.Add(grabbed.Start, TimeSpan.FromDays(days)));
                    editor.SetDates(root, start, finish);
                }
                else
                {
                    editor.Shift(root, steps);
                }
            }

            Reassign(editor, id, assignments);
        }, date: date, correction: GanttOperation.Move);
    }

    private CommitPlan PlanTimeMove(GanttSnapshot current, GanttTask grabbed, List<string> roots, DateTime time, bool calendarDays, ImmutableArray<GanttAssignment>? assignments)
    {
        var work = current.WorkOf(grabbed);
        var milestone = grabbed.Kind == GanttTaskKind.Milestone;
        var elapsed = time - grabbed.Start;
        var steps = current.Work.WorkingTime(grabbed.Start, time);
        return Plan(null, editor =>
        {
            foreach (var root in roots)
            {
                if (calendarDays)
                {
                    ShiftElapsed(editor, [current.Find(root)!, .. current.GetDescendants(root)], elapsed);
                }
                else if (String.Equals(root, grabbed.Id, StringComparison.Ordinal) && !editor.IsGroup(root))
                {
                    var (start, finish) = ScheduleRules.MoveTo(work, grabbed, work.Snap(time, milestone ? TimeSide.Point : TimeSide.Start));
                    editor.SetDates(root, start, finish);
                }
                else
                {
                    editor.Shift(root, steps);
                }
            }

            Reassign(editor, grabbed.Id, assignments);
        }, date: Dates.Day(time), correction: GanttOperation.Move);
    }

    private CommitPlan PlanTask(GanttOperation operation, string id, long value, bool calendarDays, long startVersion)
    {
        var current = Gantt.Snapshot;
        if (current.Find(id) is not { } task)
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        var needed = operation == GanttOperation.Progress ? GanttTaskPermissions.Progress : GanttTaskPermissions.Dates;
        if (current.HasChildren(id) || (task.Kind == GanttTaskKind.Milestone) || ((PermissionsOf(task) & needed) == 0))
        {
            return Plan(Reason(GanttReasonKind.NotAllowed), static _ => { });
        }

        if (operation == GanttOperation.Progress ? stamps.ProgressChanged(id, startVersion) : stamps.DatesChanged(id, startVersion))
        {
            return Plan(Reason(GanttReasonKind.Changed), static _ => { });
        }

        if (Hourly && (operation != GanttOperation.Progress))
        {
            var work = current.WorkOf(task);
            var time = MinuteAt(value);
            return operation == GanttOperation.Start
                ? Plan(time > task.Finish ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, calendarDays ? time : work.Snap(time, TimeSide.Start), task.Finish), date: Dates.Day(time), correction: operation)
                : Plan(time < task.Start ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, task.Start, calendarDays ? time : work.Snap(time, TimeSide.Finish)), date: Dates.Day(time), correction: operation);
        }

        var date = DateOnly.FromDayNumber((int)Math.Clamp(value, 0, DateOnly.MaxValue.DayNumber));
        return operation switch
        {
            GanttOperation.Progress => Plan(value is < 0 or > 100 ? Reason(GanttReasonKind.OutOfRange) : null, editor => editor.SetProgress(id, (int)value), correction: operation),
            GanttOperation.Start => Plan(date > Dates.FinishDay(task) ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, editor.WorkOf(task, false).DayStart(date), task.Finish), date: date, correction: operation),
            _ => Plan(date < Dates.StartDay(task) ? Reason(GanttReasonKind.FinishBeforeStart) : null, editor => editor.SetDates(id, task.Start, editor.WorkOf(task, false).DayEnd(date)), date: date, correction: operation)
        };
    }

    private static void ShiftElapsed(SnapshotEditor editor, IEnumerable<GanttTask> family, TimeSpan elapsed)
    {
        foreach (var task in family)
        {
            if (!editor.IsGroup(task.Id))
            {
                editor.SetDates(task.Id, Dates.Add(task.Start, elapsed), Dates.Add(task.Finish, elapsed));
            }
        }
    }

    private static int WorkingDelta(GanttSnapshot snapshot, DateOnly from, DateOnly to)
    {
        if (to == from)
        {
            return 0;
        }

        return to > from ? snapshot.CountWorkingDays(from, to.AddDays(-1)) : -snapshot.CountWorkingDays(to, from.AddDays(-1));
    }

    private GanttTask? NewTask(long start, long finish, bool calendarDays)
    {
        var current = Gantt.Snapshot;
        if (Hourly)
        {
            if ((start < 0) || (finish < start) || (finish > DateTime.MaxValue.Ticks / TimeSpan.TicksPerMinute))
            {
                return null;
            }

            var from = MinuteAt(start);
            var to = MinuteAt(finish);
            if (!calendarDays)
            {
                from = current.Work.Snap(from, TimeSide.Start);
                to = current.Work.Snap(to, TimeSide.Finish);
                if (to < from)
                {
                    to = from;
                }
            }

            return new GanttTask { Id = Gantt.NewTaskId(), Name = string.Empty, Start = from, Finish = to, ParentId = LastShownTask(current)?.ParentId };
        }

        if ((start < 0) || (finish < start) || (finish > DateOnly.MaxValue.DayNumber))
        {
            return null;
        }

        var first = DateOnly.FromDayNumber((int)start);
        var last = DateOnly.FromDayNumber((int)finish);
        if (!calendarDays)
        {
            first = current.AddWorkingDays(first, 0);
            last = current.IsWorkingDay(last) ? last : current.GetPreviousWorkingDay(last);
            if (last < first)
            {
                last = first;
            }
        }

        return new GanttTask { Id = Gantt.NewTaskId(), Name = string.Empty, Start = current.Work.DayStart(first), Finish = current.Work.DayEnd(last), ParentId = LastShownTask(current)?.ParentId };
    }

    private GanttReason? CheckConnect(GanttDependency dependency, GanttDependencyKey? replacing, long startVersion)
    {
        var current = Gantt.Snapshot;
        if (ReadOnly || ByResource)
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        if ((replacing is null) && stamps.DependencyChanged(dependency.Key, startVersion))
        {
            return Reason(GanttReasonKind.Changed);
        }

        if (current.Contains(dependency.PredecessorId) && current.Contains(dependency.SuccessorId) &&
            (!Allows(dependency.PredecessorId, GanttTaskPermissions.Dependencies) || !Allows(dependency.SuccessorId, GanttTaskPermissions.Dependencies)))
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        return DependencyRules.Check(current, dependency, replacing, id => TextFormats.Number(current, id, Numbering));
    }
}
