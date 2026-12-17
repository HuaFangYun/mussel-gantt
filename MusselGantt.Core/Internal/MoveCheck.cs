namespace MusselGantt.Internal;

internal sealed class MoveCheck
{
    private readonly TaskTable tasks;

    private readonly TaskGraph graph;

    private readonly HashSet<int> family;

    private readonly HashSet<int> reached;

    private readonly HashSet<int> reaching;

    public MoveCheck(GanttSnapshot snapshot, IEnumerable<string> roots)
    {
        tasks = snapshot.Index.Tasks;
        family = [.. roots.Select(tasks.SlotOf)];
        graph = TaskGraph.Without(tasks, family);
        reached = graph.Reach(family.Select(TaskGraph.In), true);
        reaching = graph.Reach(family.Select(graph.Out), false);
    }

    public GanttReason? Check(string parentId, Func<string, string> number)
    {
        var parent = tasks.SlotOf(parentId);
        if (family.Contains(parent) || family.Any(x => tasks.IsDescendant(parent, x)))
        {
            return new GanttReason(GanttReasonKind.SelfOrFamily) { Arguments = [number(parentId)] };
        }

        return reached.Contains(TaskGraph.In(parent)) || reaching.Contains(graph.Out(parent)) ? new GanttReason(GanttReasonKind.Cycle) : null;
    }
}
