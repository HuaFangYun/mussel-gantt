namespace MusselGantt.Internal;

internal readonly record struct CriticalOptions(int SlackLimit, bool Multiple);

internal readonly record struct CriticalState(double? Slack, bool IsCritical);

internal sealed class CriticalIndex(CriticalOptions options)
{
    private const double Tolerance = 1e-9;

    private readonly Dictionary<int, State> states = [];

    private readonly Dictionary<GanttLink, DateTime?> latest = [];

    private readonly Dictionary<GanttLink, bool> tight = [];

    private readonly PriorityQueue<int, Rank> queue = new(Comparer<Rank>.Create(static (x, y) => y.CompareTo(x)));

    private readonly HashSet<int> queued = [];

    private GanttSnapshot snapshot = GanttSnapshot.Empty;

    public CriticalOptions Options => options;

    private TaskTable Tasks => snapshot.Index.Tasks;

    public void MoveTo(GanttSnapshot next)
    {
        if (ReferenceEquals(next, snapshot))
        {
            return;
        }

        var differing = next.DifferingFrom(snapshot);
        var previous = snapshot;
        snapshot = next;
        if ((differing is null) || !Tasks.IsRanked || (!options.Multiple && (previous.Finish != next.Finish)))
        {
            Fill();
            return;
        }

        foreach (var slot in differing.Where(static x => x != TaskTable.Root))
        {
            Mark(slot, previous.Index.Tasks.At(slot), Tasks.At(slot));
        }

        Settle([.. differing]);
    }

    public CriticalState StateOf(int slot) => new(states[slot].Slack, states[slot].IsCritical);

    public DateTime? LateFinishOf(int slot) =>
        (states[slot].Slack is { } days) && !Tasks[slot].IsGroup ? Shift(snapshot.Index.WorkAt(slot), Tasks[slot].Task, days) : null;

    public bool IsCritical(GanttLink link)
    {
        if (!states[link.From].IsCritical || !states[link.To].IsCritical)
        {
            return false;
        }

        if (!tight.TryGetValue(link, out var result))
        {
            result = Leaves(link.To).Any(x => states[x].IsCritical && Reaches(link, x));
            tight[link] = result;
        }

        return result;
    }

    private void Fill()
    {
        states.Clear();
        latest.Clear();
        tight.Clear();
        foreach (var slot in TaskGraph.Backward(Tasks))
        {
            states[slot] = Calculate(slot);
            foreach (var link in Tasks[slot].Incoming.Items)
            {
                latest[link] = LatestOf(link);
            }
        }
    }

    private void Mark(int slot, TaskNode? before, TaskNode? after)
    {
        if ((before is not null) && !ReferenceEquals(before.Incoming, after?.Incoming))
        {
            foreach (var link in before.Incoming.Items)
            {
                latest.Remove(link);
                tight.Remove(link);
            }
        }

        if (after is null)
        {
            states.Remove(slot);
            return;
        }

        Enqueue(slot);
        if ((before is null) || !ReferenceEquals(before.Outgoing, after.Outgoing) || ((after.Outgoing.Count > 0) && (before.Task.Start != after.Task.Start)) || (before.Task.Deadline != after.Task.Deadline))
        {
            EnqueueLeaves(slot);
        }
    }

    private void Settle(HashSet<int> changed)
    {
        while (queue.TryDequeue(out var slot, out _))
        {
            queued.Remove(slot);
            var node = Tasks[slot];
            var state = Calculate(slot);
            if (!node.IsGroup && !changed.Contains(slot) && (states[slot] == state))
            {
                continue;
            }

            states[slot] = state;
            foreach (var link in node.Incoming.Items)
            {
                tight.Remove(link);
                var limit = LatestOf(link);
                if (!latest.TryGetValue(link, out var known) || (known != limit))
                {
                    latest[link] = limit;
                    EnqueueLeaves(link.From);
                }
            }

            if (node.Parent != TaskTable.Root)
            {
                Enqueue(node.Parent);
            }
        }
    }

    private void Enqueue(int slot)
    {
        if (queued.Add(slot))
        {
            queue.Enqueue(slot, Tasks[slot].In);
        }
    }

    private void EnqueueLeaves(int slot)
    {
        foreach (var leaf in Leaves(slot))
        {
            Enqueue(leaf);
        }
    }

    private IEnumerable<int> Leaves(int slot) => Tasks[slot].IsGroup ? Tasks.Subtree(slot).Where(x => !Tasks[x].IsGroup) : [slot];

    private State Calculate(int slot)
    {
        var node = Tasks[slot];
        if (!node.IsGroup)
        {
            var work = snapshot.Index.WorkAt(slot);
            var days = DaysOf(slot, work);
            return node.Task.Progress < 100 ? new State(days, days, OuterOf(work, node.Task, days), days <= options.SlackLimit + Tolerance) : new State(days, null, null, false);
        }

        double? least = null;
        var critical = false;
        foreach (var child in node.Children.Items)
        {
            var state = states[child];
            least = (state.Outer is { } days) && !(least <= days) ? days : least;
            critical |= state.IsCritical;
        }

        return new State(0, least, least, critical);
    }

    private double DaysOf(int slot, WorkCalendar work)
    {
        var task = Tasks[slot].Task;
        double? value = options.Multiple ? null : work.Days(task.Finish, snapshot.Finish!.Value);
        var bound = LatestFinish(work, task);
        for (var current = slot; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            var owner = Tasks[current];
            if (owner.Task.Deadline is { } deadline)
            {
                bound = (bound is { } known) && (known <= deadline) ? known : deadline;
            }

            foreach (var link in owner.Outgoing.Items)
            {
                var starts = link.Dependency.Type is GanttDependencyType.StartToStart or GanttDependencyType.StartToFinish;
                if ((current != slot) && starts && (task.Start != owner.Task.Start))
                {
                    continue;
                }

                if (latest[link] is { } anchor)
                {
                    var limit = work.Days(starts ? task.Start : task.Finish, anchor);
                    value = value is { } least ? Math.Min(least, limit) : limit;
                }
            }
        }

        var days = value ?? 0;
        return Math.Round(bound is { } time ? Math.Min(days, work.Days(task.Finish, time)) : days, 9);
    }

    private double OuterOf(WorkCalendar work, GanttTask task, double days) =>
        ReferenceEquals(work, snapshot.Work) || (Shift(work, task, days) is not { } time) ? days : Math.Round(snapshot.Work.Days(task.Finish, time), 9);

    private DateTime? LatestOf(GanttLink link)
    {
        DateTime? result = null;
        foreach (var leaf in Leaves(link.To))
        {
            var task = Tasks[leaf].Task;
            if ((LatestAnchor(snapshot.CalendarIndex.Of(task.CalendarId), snapshot.Index.WorkAt(leaf), link.Dependency, task, states[leaf].Days) is { } anchor) && !(result <= anchor))
            {
                result = anchor;
            }
        }

        return result;
    }

    private bool Reaches(GanttLink link, int leaf)
    {
        var successor = Tasks[leaf].Task;
        var work = snapshot.Index.WorkAt(leaf);
        try
        {
            var (end, bound) = ScheduleRules.Bound(snapshot.CalendarIndex.Of(successor.CalendarId), work, link.Dependency, Tasks[link.From].Task, successor);
            return work.Compare(end == GanttTaskEnd.Start ? successor.Start : successor.Finish, bound) <= 0;
        }
        catch (GanttException)
        {
            return false;
        }
    }

    private static DateTime? LatestFinish(WorkCalendar work, GanttTask task)
    {
        try
        {
            return ConstraintRules.LatestFinish(work, task);
        }
        catch (GanttException)
        {
            return null;
        }
    }

    private static DateTime? LatestAnchor(WorkCalendar lagWork, WorkCalendar work, GanttDependency dependency, GanttTask successor, double days)
    {
        try
        {
            var milestone = successor.Kind == GanttTaskKind.Milestone;
            var end = ScheduleRules.Target(dependency.Type, milestone);
            var point = end == GanttTaskEnd.Start ? successor.Start : successor.Finish;
            var late = days == 0 ? point : work.AddDays(point, days, ScheduleRules.SideOf(end, milestone));
            var lag = dependency.Lag;
            return lag.Unit switch
            {
                GanttLagUnit.CalendarDays => lagWork.AddElapsed(lagWork.At(lagWork.Ticks(late), TimeSide.Start), -lag.Value, TimeSide.Point),
                GanttLagUnit.WorkingHours or GanttLagUnit.WorkingMinutes => lagWork.At(lagWork.Ticks(late) - Dates.TicksOf(lag), TimeSide.Start),
                _ => lagWork.AtDays(lagWork.Days(late) - lag.Value, TimeSide.Start)
            };
        }
        catch (GanttException)
        {
            return null;
        }
    }

    private static DateTime? Shift(WorkCalendar work, GanttTask task, double days)
    {
        try
        {
            return days == 0 ? task.Finish : work.AddDays(task.Finish, days, ScheduleRules.SideOf(GanttTaskEnd.Finish, task.Kind == GanttTaskKind.Milestone));
        }
        catch (GanttException)
        {
            return null;
        }
    }

    private readonly record struct State(double Days, double? Slack, double? Outer, bool IsCritical);
}
