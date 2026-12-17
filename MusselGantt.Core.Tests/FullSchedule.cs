namespace MusselGantt;

using MusselGantt.Internal;

internal sealed class FullSchedule
{
    private readonly GanttSnapshot source;

    private readonly Dictionary<string, GanttTask> tasks;

    private readonly HashSet<string> placed = new(StringComparer.Ordinal);

    private readonly HashSet<string> finished = new(StringComparer.Ordinal);

    private FullSchedule(GanttSnapshot source)
    {
        this.source = source;
        tasks = source.Tasks.ToDictionary(static x => x.Id, StringComparer.Ordinal);
    }

    public static ImmutableArray<GanttTask> Of(GanttSnapshot source)
    {
        var schedule = new FullSchedule(source);
        foreach (var task in source.Tasks)
        {
            schedule.Finish(task.Id);
        }

        return [.. source.Tasks.Select(x => schedule.tasks[x.Id])];
    }

    private IEnumerable<GanttDependency> PredecessorsOf(string id) => source.Dependencies.Where(x => String.Equals(x.SuccessorId, id, StringComparison.Ordinal));

    private void Place(string id)
    {
        if (!placed.Add(id))
        {
            return;
        }

        if (tasks[id].ParentId is { } parentId)
        {
            Place(parentId);
        }

        foreach (var dependency in PredecessorsOf(id))
        {
            Finish(dependency.PredecessorId);
        }

        if (!source.HasChildren(id))
        {
            tasks[id] = Placed(tasks[id]);
        }
    }

    private void Finish(string id)
    {
        if (!finished.Add(id))
        {
            return;
        }

        if (!source.HasChildren(id))
        {
            Place(id);
            return;
        }

        foreach (var child in source.GetChildren(id))
        {
            Finish(child.Id);
        }

        GanttTask[] leaves = [.. source.GetDescendants(id).Where(x => !source.HasChildren(x.Id)).Select(x => tasks[x.Id])];
        tasks[id] = tasks[id] with { Start = leaves.Min(static x => x.Start), Finish = leaves.Max(static x => x.Finish), Progress = ProgressOf(leaves) };
    }

    private int ProgressOf(GanttTask[] leaves)
    {
        long[] minutes = [.. leaves.Select(x => x.Kind == GanttTaskKind.Milestone ? 0 : source.WorkOf(x).WorkingTime(x.Start, x.Finish).Ticks / TimeSpan.TicksPerMinute)];
        return minutes.Sum() > 0
            ? (int)(leaves.Zip(minutes, static (x, y) => x.Progress * y).Sum() / minutes.Sum())
            : Array.TrueForAll(leaves, static x => x.Progress == 100) ? 100 : 0;
    }

    private GanttTask Placed(GanttTask task)
    {
        if ((task.Mode == GanttTaskMode.Manual) || (task.Progress != 0))
        {
            return task;
        }

        var work = source.WorkOf(task);
        DateTime? startBound = null;
        DateTime? finishBound = null;
        for (var current = task; current is not null; current = current.ParentId is { } parentId ? tasks[parentId] : null)
        {
            foreach (var dependency in PredecessorsOf(current.Id))
            {
                var (end, bound) = ScheduleRules.Bound(source.CalendarIndex.Of(task.CalendarId), work, dependency, tasks[dependency.PredecessorId], task);
                startBound = end == GanttTaskEnd.Start ? ScheduleRules.Max(startBound, bound) : startBound;
                finishBound = end == GanttTaskEnd.Finish ? ScheduleRules.Max(finishBound, bound) : finishBound;
            }
        }

        var target = ConstraintRules.FixedStart(work, task) ?? Free(task, work, startBound, finishBound);
        if (target == task.Start)
        {
            return task;
        }

        var (start, finish) = ScheduleRules.MoveTo(work, task, target);
        return task with { Start = start, Finish = finish };
    }

    private static DateTime Free(GanttTask task, WorkCalendar work, DateTime? startBound, DateTime? finishBound)
    {
        var (lowerStart, lowerFinish) = ConstraintRules.Lower(work, task);
        var earliest = ScheduleRules.EarliestStart(work, task, ScheduleRules.Max(startBound, lowerStart), ScheduleRules.Max(finishBound, lowerFinish)) ?? task.Start;
        var target = (task.Mode == GanttTaskMode.AsSoonAsPossible) || (work.Compare(earliest, task.Start) > 0) ? earliest : task.Start;
        return (ConstraintRules.LatestStart(work, task) is { } latest) && (work.Compare(target, latest) > 0) ? latest : target;
    }
}

internal sealed class SchedulePaths
{
    private readonly Dictionary<string, List<string>> next = new(StringComparer.Ordinal);

    public SchedulePaths(GanttSnapshot snapshot, GanttDependencyKey? replacing, IReadOnlyCollection<string> detached)
    {
        foreach (var task in snapshot.Tasks)
        {
            if (!snapshot.GetChildren(task.Id).Any(x => !detached.Contains(x.Id)))
            {
                Add($"in {task.Id}", $"out {task.Id}");
            }

            if ((task.ParentId is { } parentId) && !detached.Contains(task.Id))
            {
                Add($"in {parentId}", $"in {task.Id}");
                Add($"out {task.Id}", $"out {parentId}");
            }
        }

        foreach (var dependency in snapshot.Dependencies.Where(x => x.Key != replacing))
        {
            Add($"out {dependency.PredecessorId}", $"in {dependency.SuccessorId}");
        }
    }

    public bool Reaches(string from, string to)
    {
        HashSet<string> seen = [from];
        var open = new Stack<string>(seen);
        while (open.TryPop(out var node))
        {
            foreach (var other in next.GetValueOrDefault(node) ?? [])
            {
                if (seen.Add(other))
                {
                    open.Push(other);
                }
            }
        }

        return seen.Contains(to);
    }

    private void Add(string from, string to)
    {
        if (!next.TryGetValue(from, out var list))
        {
            list = [];
            next[from] = list;
        }

        list.Add(to);
    }
}
