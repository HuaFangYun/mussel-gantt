namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Globalization;

internal interface IElementReader
{
    GanttTask? Find(string id);

    GanttResource? FindResource(string id);
}

internal sealed class SnapshotIndex(TaskTable tasks, RowTable rows, LinkTable links, ResourceTable resources, CalendarIndex calendars)
{
    public TaskTable Tasks { get; } = tasks;

    public RowTable Rows { get; } = rows;

    public LinkTable Links { get; } = links;

    public ResourceTable Resources { get; } = resources;

    public AssignmentTable? Assignments { get; private set; }

    public int[]? Violated { get; private set; }

    public ImmutableArray<GanttTask> TopLevel
    {
        get
        {
            if (field.IsDefault)
            {
                field = ChildrenOf(TaskTable.Root);
            }

            return field;
        }
    }

    public ImmutableArray<GanttViolation> Violations
    {
        get
        {
            if (field.IsDefault)
            {
                field = CollectViolations();
            }

            return field;
        }
    }

    public static SnapshotIndex Of(ImmutableArray<GanttTask> items, ImmutableArray<GanttDependency> dependencies, ImmutableArray<GanttResource> resources, CalendarIndex calendars, LinkTable? previous = null)
    {
        var tasks = new TaskTable { IsRanked = false };
        foreach (var task in items)
        {
            var parent = task.ParentId is { } parentId ? Math.Max(tasks.SlotOf(parentId), TaskTable.Root) : TaskTable.Root;
            tasks.Add(task, parent, tasks[parent].Children.Count);
        }

        var table = new ResourceTable(resources);
        var links = ImmutableArray.CreateBuilder<GanttLink>(dependencies.Length);
        for (var i = 0; i < dependencies.Length; i++)
        {
            var from = tasks.SlotOf(dependencies[i].PredecessorId);
            var to = tasks.SlotOf(dependencies[i].SuccessorId);
            var link = new GanttLink(dependencies[i], previous?.Links[i].Order ?? i, from, to);
            links.Add(link);
            if ((from >= 0) && (to >= 0))
            {
                tasks.AddLink(link);
            }
        }

        var (rows, _) = RowTable.Of(tasks);
        var index = new SnapshotIndex(tasks, rows, new LinkTable(links.MoveToImmutable(), dependencies, previous?.Next ?? dependencies.Length), table, calendars);
        foreach (var slot in rows.Slots)
        {
            if (!tasks[slot].IsGroup)
            {
                tasks.SetTotals(slot, TaskTotals.Of(index.WorkAt(slot), tasks[slot].Task));
            }
        }

        return index;
    }

    public WorkCalendar WorkAt(int slot)
    {
        var node = Tasks[slot];
        return node.Work ??= calendars.WorkOf(node.Task, node.IsGroup, Resources.ById);
    }

    public ImmutableArray<GanttTask> ChildrenOf(int slot)
    {
        var children = Tasks[slot].Children.Items;
        var builder = ImmutableArray.CreateBuilder<GanttTask>(children.Length);
        foreach (var child in children)
        {
            builder.Add(Tasks[child].Task);
        }

        return builder.MoveToImmutable();
    }

    public int PositionOf(int slot)
    {
        var siblings = Tasks[Tasks[slot].Parent].Children;
        var row = Rows.RowOf(slot);
        var low = 0;
        var high = siblings.Count - 1;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (Rows.RowOf(siblings[middle]) < row)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low + 1;
    }

    public string WbsOf(int slot)
    {
        var number = PositionOf(slot).ToString(CultureInfo.InvariantCulture);
        for (var current = Tasks[slot].Parent; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            number = String.Concat(PositionOf(current).ToString(CultureInfo.InvariantCulture), ".", number);
        }

        return number;
    }

    public int FindWbs(string number)
    {
        var slot = TaskTable.Root;
        foreach (var part in number.Split('.'))
        {
            var children = Tasks[slot].Children;
            if (!Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var position) || (position < 1) || (position > children.Count))
            {
                return -1;
            }

            slot = children[position - 1];
        }

        return String.Equals(WbsOf(slot), number, StringComparison.Ordinal) ? slot : -1;
    }

    public ReadOnlySpan<int> AssignedTo(string resourceId) => (Assignments ??= AssignmentTable.Of(Tasks, Rows)).SlotsOf(resourceId);

    public ImmutableArray<GanttViolation> ViolationsOf(int slot)
    {
        var node = Tasks[slot];
        if (node.IsGroup)
        {
            return [];
        }

        if (node.Violations.IsDefault)
        {
            node.Violations = Check(slot);
        }

        return node.Violations;
    }

    public bool IsViolated(GanttLink link)
    {
        var node = Tasks[link.To];
        if (!node.IsGroup)
        {
            return ViolationsOf(link.To).Any(x => ReferenceEquals(x.Dependency, link.Dependency));
        }

        node.Violated ??=
        [
            .. Tasks.Subtree(link.To)
                .SelectMany(x => ViolationsOf(x))
                .Select(static x => x.Dependency)
                .OfType<GanttDependency>()
                .Where(x => String.Equals(x.SuccessorId, link.Dependency.SuccessorId, StringComparison.Ordinal))
                .Distinct()
        ];
        return node.Violated.Contains(link.Dependency);
    }

    public void Inherit(SnapshotIndex source, IReadOnlySet<int>? assigned, IReadOnlySet<int>? rechecked)
    {
        if (assigned is not null)
        {
            Assignments = assigned.Count > 0 ? source.Assignments?.After(assigned, source.Tasks, Tasks, Rows) : source.Assignments;
        }

        if ((rechecked is not null) && (source.Violated is not null))
        {
            Violated =
            [
                .. source.Violated.Where(x => !rechecked.Contains(x) && (Tasks.At(x) is { IsGroup: false })),
                .. rechecked.Where(x => (Tasks.At(x) is { IsGroup: false }) && !ViolationsOf(x).IsEmpty)
            ];
        }
    }

    private ImmutableArray<GanttViolation> CollectViolations()
    {
        Violated ??= [.. Rows.Slots.ToArray().Where(x => !ViolationsOf(x).IsEmpty)];
        var found = new List<(long Order, int Row, GanttViolation Violation)>();
        foreach (var slot in Violated)
        {
            foreach (var violation in ViolationsOf(slot))
            {
                var link = violation.Dependency is { } dependency ? Tasks.LinkOf(dependency.Key) : null;
                found.Add((link?.Order ?? Int64.MaxValue, Rows.RowOf(slot), violation));
            }
        }

        found.Sort(static (x, y) => x.Order != y.Order ? x.Order.CompareTo(y.Order) : x.Row.CompareTo(y.Row));
        return [.. found.Select(static x => x.Violation)];
    }

    private ImmutableArray<GanttViolation> Check(int slot)
    {
        var node = Tasks[slot];
        List<(long Order, GanttViolation Violation)>? found = null;
        for (var current = slot; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            foreach (var link in Tasks[current].Incoming.Items)
            {
                if (Check(link, slot) is { } violation)
                {
                    found ??= [];
                    found.Add((link.Order, violation));
                }
            }
        }

        var constraint = ConstraintRules.Check(WorkAt(slot), node.Task);
        if (found is null)
        {
            return constraint is null ? [] : [constraint];
        }

        found.Sort(static (x, y) => x.Order.CompareTo(y.Order));
        return constraint is null ? [.. found.Select(static x => x.Violation)] : [.. found.Select(static x => x.Violation), constraint];
    }

    private GanttViolation? Check(GanttLink link, int slot)
    {
        var task = Tasks[slot].Task;
        try
        {
            var work = WorkAt(slot);
            var (end, bound) = ScheduleRules.Bound(calendars.Of(task.CalendarId), work, link.Dependency, Tasks[link.From].Task, task);
            var actual = end == GanttTaskEnd.Start ? task.Start : task.Finish;
            return work.Compare(actual, bound) < 0 ? new GanttViolation(task.Id, end, bound, link.Dependency, null) : null;
        }
        catch (GanttException)
        {
            return new GanttViolation(task.Id, GanttTaskEnd.Start, DateTime.MaxValue, link.Dependency, null);
        }
    }
}
