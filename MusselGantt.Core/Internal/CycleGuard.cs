namespace MusselGantt.Internal;

internal sealed class CycleGuard
{
    private readonly ScheduleGraph accepted;

    private readonly int[] component;

    private readonly int[] sizes;

    public CycleGuard(TaskTable tasks, IEnumerable<GanttDependency> candidates)
    {
        component = new ScheduleGraph(tasks, candidates).Components(out sizes);
        accepted = new ScheduleGraph(tasks, []);
    }

    public bool TryAccept(GanttDependency dependency)
    {
        var (from, to) = accepted.EdgeOf(dependency);
        var area = component[from];
        if ((component[to] == area) && (sizes[area] > 1) && accepted.Reaches(to, from, component))
        {
            return false;
        }

        accepted.Add(from, to);
        return true;
    }
}
