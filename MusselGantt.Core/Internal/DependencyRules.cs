namespace MusselGantt.Internal;

internal static class DependencyRules
{
    public static GanttReason? Check(GanttSnapshot snapshot, GanttDependency candidate, GanttDependencyKey? replacing, Func<string, string> number)
    {
        var predecessor = candidate.PredecessorId;
        var successor = candidate.SuccessorId;
        if (!snapshot.Contains(predecessor))
        {
            return Reason(GanttReasonKind.MissingTask, predecessor);
        }

        if (!snapshot.Contains(successor))
        {
            return Reason(GanttReasonKind.MissingTask, successor);
        }

        if (IsFamily(snapshot, predecessor, successor))
        {
            return Reason(GanttReasonKind.SelfOrFamily, number(successor));
        }

        if (Joined(snapshot, predecessor, successor, replacing))
        {
            return Reason(GanttReasonKind.Duplicate, number(successor));
        }

        if (snapshot.HasChildren(successor) && (candidate.Type is GanttDependencyType.FinishToFinish or GanttDependencyType.StartToFinish))
        {
            return new GanttReason(GanttReasonKind.GroupSuccessor);
        }

        var tasks = snapshot.Index.Tasks;
        var graph = Graph(tasks, replacing);
        return graph.Reaches(TaskGraph.In(tasks.SlotOf(successor)), graph.Out(tasks.SlotOf(predecessor))) ? new GanttReason(GanttReasonKind.Cycle) : null;
    }

    public static Dictionary<string, GanttReasonKind> Unconnectable(GanttSnapshot snapshot, string fixedId, bool fixedIsPredecessor, GanttDependencyKey? replacing)
    {
        var result = new Dictionary<string, GanttReasonKind>(StringComparer.Ordinal);
        if (!snapshot.Contains(fixedId))
        {
            return result;
        }

        result[fixedId] = GanttReasonKind.SelfOrFamily;
        foreach (var ancestor in snapshot.GetAncestors(fixedId))
        {
            result[ancestor.Id] = GanttReasonKind.SelfOrFamily;
        }

        foreach (var descendant in snapshot.GetDescendants(fixedId))
        {
            result[descendant.Id] = GanttReasonKind.SelfOrFamily;
        }

        foreach (var dependency in snapshot.GetPredecessors(fixedId))
        {
            if (dependency.Key != replacing)
            {
                result.TryAdd(dependency.PredecessorId, GanttReasonKind.Duplicate);
            }
        }

        foreach (var dependency in snapshot.GetSuccessors(fixedId))
        {
            if (dependency.Key != replacing)
            {
                result.TryAdd(dependency.SuccessorId, GanttReasonKind.Duplicate);
            }
        }

        var tasks = snapshot.Index.Tasks;
        var graph = Graph(tasks, replacing);
        var slot = tasks.SlotOf(fixedId);
        foreach (var node in fixedIsPredecessor ? graph.Reach([graph.Out(slot)], false) : graph.Reach([TaskGraph.In(slot)], true))
        {
            var other = TaskGraph.SlotOf(node);
            if (node == (fixedIsPredecessor ? TaskGraph.In(other) : graph.Out(other)))
            {
                result.TryAdd(tasks[other].Task.Id, GanttReasonKind.Cycle);
            }
        }

        return result;
    }

    private static bool IsFamily(GanttSnapshot snapshot, string first, string second)
    {
        var tasks = snapshot.Index.Tasks;
        var x = tasks.SlotOf(first);
        var y = tasks.SlotOf(second);
        return (x == y) || tasks.IsDescendant(x, y) || tasks.IsDescendant(y, x);
    }

    private static bool Joined(GanttSnapshot snapshot, string first, string second, GanttDependencyKey? replacing)
    {
        var forward = new GanttDependencyKey(first, second);
        var backward = new GanttDependencyKey(second, first);
        return ((forward != replacing) && (snapshot.FindDependency(first, second) is not null)) ||
            ((backward != replacing) && (snapshot.FindDependency(second, first) is not null));
    }

    private static TaskGraph Graph(TaskTable tasks, GanttDependencyKey? replacing) => new(tasks) { Skipped = replacing is { } key ? tasks.LinkOf(key) : null };

    private static GanttReason Reason(GanttReasonKind kind, string argument) => new(kind) { Arguments = [argument] };
}
