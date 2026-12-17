namespace MusselGantt.Internal;

internal sealed class AssignmentTable
{
    private readonly Dictionary<string, int[]> slots;

    private AssignmentTable(Dictionary<string, int[]> slots) => this.slots = slots;

    public static AssignmentTable Of(TaskTable tasks, RowTable rows)
    {
        var lists = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        foreach (var slot in rows.Slots)
        {
            foreach (var assignment in tasks[slot].Task.Assignments)
            {
                if (!lists.TryGetValue(assignment.ResourceId, out var list))
                {
                    list = [];
                    lists[assignment.ResourceId] = list;
                }

                list.Add(slot);
            }
        }

        return new AssignmentTable(lists.ToDictionary(static x => x.Key, static x => x.Value.ToArray(), StringComparer.Ordinal));
    }

    public ReadOnlySpan<int> SlotsOf(string resourceId) => slots.TryGetValue(resourceId, out var list) ? list : [];

    public AssignmentTable After(IReadOnlySet<int> touched, TaskTable before, TaskTable tasks, RowTable rows)
    {
        var resources = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slot in touched)
        {
            foreach (var node in (TaskNode?[])[before.At(slot), tasks.At(slot)])
            {
                resources.UnionWith(node?.Task.Assignments.Select(static x => x.ResourceId) ?? []);
            }
        }

        var lists = new Dictionary<string, int[]>(slots, StringComparer.Ordinal);
        foreach (var id in resources)
        {
            int[] list =
            [
                .. SlotsOf(id).ToArray().Where(x => !touched.Contains(x)),
                .. touched.Where(x => tasks.At(x)?.Task.Assignments.Any(a => String.Equals(a.ResourceId, id, StringComparison.Ordinal)) ?? false)
            ];
            Array.Sort(list, (x, y) => rows.RowOf(x).CompareTo(rows.RowOf(y)));
            if (list.Length > 0)
            {
                lists[id] = list;
            }
            else
            {
                lists.Remove(id);
            }
        }

        return new AssignmentTable(lists);
    }
}
