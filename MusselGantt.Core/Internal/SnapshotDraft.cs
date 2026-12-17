namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Runtime.InteropServices;

internal sealed class SnapshotDraft : IElementReader
{
    private const GanttChangeParts WorkParts = GanttChangeParts.Calendar | GanttChangeParts.Assignments;

    private const GanttChangeParts TotalsParts = GanttChangeParts.Dates | GanttChangeParts.Progress | GanttChangeParts.Kind | WorkParts;

    private const GanttChangeParts ViolationParts = GanttChangeParts.Kind | GanttChangeParts.Constraint | WorkParts;

    private const int AssignedLimit = 256;

    private readonly GanttSnapshot source;

    private readonly List<RowMove> moves = [];

    private readonly List<(long Order, GanttLink? Link)> linked = [];

    private readonly HashSet<int> written = [];

    private readonly HashSet<int> assigned = [];

    private readonly HashSet<int> rechecked = [];

    private readonly HashSet<int> dated = [];

    private readonly HashSet<int> suspects = [];

    private bool recheckedAll;

    private bool ownsResources;

    private long order;

    public SnapshotDraft(GanttSnapshot source)
    {
        this.source = source.IsSparse ? source.Compacted() : source;
        var index = this.source.Index;
        Tasks = source.Tasks.IsEmpty ? new TaskTable() : index.Tasks.Fork();
        Resources = index.Resources;
        Calendars = source.CalendarIndex;
        StatusDate = source.StatusDate;
        order = index.Links.Next;
    }

    private SnapshotDraft(SnapshotDraft parent)
    {
        source = parent.source;
        Tasks = parent.Tasks.Fork();
        Resources = parent.Resources;
        Calendars = parent.Calendars;
        StatusDate = parent.StatusDate;
        order = parent.order;
    }

    public TaskTable Tasks { get; private set; }

    public ResourceTable Resources { get; private set; }

    public CalendarIndex Calendars { get; private set; }

    public DateTime? StatusDate { get; set; }

    public GanttTask? Find(string id) => Tasks.Find(id)?.Task;

    public GanttResource? FindResource(string id) => Resources.Find(id);

    public SnapshotDraft Branch() => new(this);

    public void Accept(SnapshotDraft branch)
    {
        Tasks = branch.Tasks;
        Resources = branch.Resources;
        Calendars = branch.Calendars;
        StatusDate = branch.StatusDate;
        order = branch.order;
        moves.AddRange(branch.moves);
        linked.AddRange(branch.linked);
        written.UnionWith(branch.written);
        assigned.UnionWith(branch.assigned);
        rechecked.UnionWith(branch.rechecked);
        recheckedAll |= branch.recheckedAll;
    }

    public (TaskTable Tasks, int Moves) Save() => (Tasks.Fork(), moves.Count);

    public void Restore((TaskTable Tasks, int Moves) saved)
    {
        Tasks = saved.Tasks;
        moves.RemoveRange(saved.Moves, moves.Count - saved.Moves);
    }

    public WorkCalendar WorkAt(int slot)
    {
        var node = Tasks[slot];
        return node.Work ??= Calendars.WorkOf(node.Task, node.IsGroup, Resources.ById);
    }

    public int Add(GanttTask task, int parent, int index)
    {
        var slot = Tasks.Add(task, parent, index);
        Enter(parent);
        TaskGraph.Place(Tasks, slot, index);
        Recount(slot);
        LogMove(slot, 0, 1);
        MarkAssigned(slot);
        suspects.Add(slot);
        return slot;
    }

    public void Move(int slot, int parent, int index)
    {
        var oldParent = Tasks[slot].Parent;
        if (parent == oldParent)
        {
            Tasks.Reorder(slot, index);
        }
        else
        {
            Tasks.Move(slot, parent, index);
            Enter(parent);
            Leave(oldParent);
            suspects.Add(slot);
        }

        var members = Tasks.Subtree(slot);
        LogMove(slot, members.Count, members.Count);
        members.ForEach(MarkAssigned);
    }

    public void Remove(int slot)
    {
        var parent = Tasks[slot].Parent;
        var members = Tasks.Subtree(slot);
        members.ForEach(MarkAssigned);
        LogMove(slot, members.Count, 0);
        Tasks.Remove(slot);
        Leave(parent);
    }

    public void Write(int slot, GanttTask task, GanttChangeParts parts)
    {
        Tasks.Write(slot, task);
        written.Add(slot);
        if ((parts & GanttChangeParts.Dates) != GanttChangeParts.None)
        {
            dated.Add(slot);
        }

        if ((parts & GanttChangeParts.Assignments) != GanttChangeParts.None)
        {
            assigned.Add(slot);
        }

        if ((parts & WorkParts) != GanttChangeParts.None)
        {
            Tasks.Edit(slot).Work = null;
        }

        if ((parts & ViolationParts) != GanttChangeParts.None)
        {
            suspects.Add(slot);
        }

        if (((parts & TotalsParts) != GanttChangeParts.None) && !Tasks[slot].IsGroup)
        {
            Recount(slot);
        }
    }

    public bool AddLink(GanttDependency dependency, long? position = null)
    {
        if (!Rank())
        {
            return false;
        }

        var link = CreateLink(dependency, position ?? order);
        Tasks.AddLink(link);
        if (!TaskGraph.Connect(Tasks, link))
        {
            Tasks.RemoveLink(link);
            return false;
        }

        Log(link);
        return true;
    }

    public void AddCheckedLink(GanttDependency dependency)
    {
        var link = CreateLink(dependency, order);
        Tasks.AddLink(link);
        Tasks.IsRanked = false;
        Log(link);
    }

    public void ReplaceLink(GanttLink link, GanttDependency dependency)
    {
        var replacement = new GanttLink(dependency, link.Order, link.From, link.To);
        Tasks.RemoveLink(link);
        Tasks.AddLink(replacement);
        Log(replacement);
    }

    public void RemoveLink(GanttLink link)
    {
        Tasks.RemoveLink(link);
        linked.Add((link.Order, null));
        suspects.Add(link.To);
    }

    public bool Join(IReadOnlyCollection<int> roots) => TaskGraph.Join(Tasks, roots);

    public bool Rank() => Tasks.IsRanked || TaskGraph.Arrange(Tasks);

    public ResourceTable EditResources()
    {
        if (!ownsResources)
        {
            Resources = new ResourceTable(Resources.Items);
            ownsResources = true;
        }

        return Resources;
    }

    public void SetCalendars(CalendarIndex value)
    {
        Calendars = value;
        recheckedAll = true;
        foreach (var slot in Tasks.Subtree(TaskTable.Root).Skip(1))
        {
            Tasks.Edit(slot).Forget();
            if (!Tasks[slot].IsGroup)
            {
                Recount(slot);
            }
        }
    }

    public void RenameTask(string id, TaskNumbers numbers, Func<GanttTask, GanttTask> mapTask, Func<GanttDependency, GanttDependency> mapDependency)
    {
        var slot = Tasks.SlotOf(id);
        Tasks.Numbers = numbers;
        foreach (var member in (int[])[slot, .. Tasks[slot].Children.Items])
        {
            Write(member, mapTask(Tasks[member].Task), GanttChangeParts.None);
        }

        foreach (var link in (GanttLink[])[.. Tasks[slot].Incoming.Items, .. Tasks[slot].Outgoing.Items])
        {
            ReplaceLink(link, mapDependency(link.Dependency));
        }

        suspects.Add(slot);
        Recheck();
    }

    public void RenameResource(Func<GanttResource, GanttResource> mapResource, Func<GanttTask, GanttTask> mapTask)
    {
        Resources = new ResourceTable([.. Resources.Items.Select(mapResource)]);
        foreach (var slot in Tasks.Subtree(TaskTable.Root).Skip(1))
        {
            var task = mapTask(Tasks[slot].Task);
            if (!ReferenceEquals(task, Tasks[slot].Task))
            {
                Write(slot, task, GanttChangeParts.Assignments);
            }
        }
    }

    public void Refresh(int slot)
    {
        Tasks.Edit(slot).Work = null;
        suspects.Add(slot);
        if (!Tasks[slot].IsGroup)
        {
            Recount(slot);
        }
    }

    public void Recheck()
    {
        var leaves = new HashSet<int>();
        var seen = new HashSet<int>();
        foreach (var slot in suspects)
        {
            Collect(slot, leaves, seen);
        }

        foreach (var slot in dated)
        {
            if (Tasks.At(slot) is not { } node)
            {
                continue;
            }

            if (!node.IsGroup)
            {
                leaves.Add(slot);
            }

            foreach (var link in node.Outgoing.Items)
            {
                Collect(link.To, leaves, seen);
            }
        }

        suspects.Clear();
        dated.Clear();
        var ancestors = new HashSet<int>();
        foreach (var leaf in leaves)
        {
            Tasks.Edit(leaf).Violations = default;
            for (var current = Tasks[leaf].Parent; (current != TaskTable.Root) && ancestors.Add(current); current = Tasks[current].Parent)
            {
                if (Tasks[current].Incoming.Count > 0)
                {
                    Tasks.Edit(current).Violated = null;
                }
            }
        }

        rechecked.UnionWith(leaves);
    }

    public GanttSnapshot Build(long version)
    {
        Tasks.Tighten(TaskTable.Root);
        var tasks = Tasks.Fork();
        var index = source.Index;
        var (rows, items) = moves.Count > 0 ? index.Rows.After(moves, tasks, source.Tasks) : (index.Rows, source.Tasks);
        if (written.Count > 0)
        {
            items = Written(items, rows, tasks, items != source.Tasks);
        }

        var links = linked.Count > 0 ? index.Links.With(linked, order) : index.Links;
        var result = new SnapshotIndex(tasks, rows, links, Resources, Calendars);
        ownsResources = false;
        result.Inherit(index, assigned.Count <= AssignedLimit ? assigned : null, recheckedAll ? null : rechecked);
        return new GanttSnapshot(version, items, links.Items, Resources.Items, Calendars, StatusDate, result);
    }

    private ImmutableArray<GanttTask> Written(ImmutableArray<GanttTask> items, RowTable rows, TaskTable tasks, bool owned)
    {
        var result = owned ? ImmutableCollectionsMarshal.AsArray(items)! : [.. items];
        foreach (var slot in written)
        {
            if (rows.RowOf(slot) is >= 0 and var row)
            {
                result[row] = tasks[slot].Task;
            }
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);
    }

    private void LogMove(int slot, int removed, int added)
    {
        if (moves.Count <= RowTable.MoveLimit)
        {
            moves.Add(new RowMove(slot, removed, added, added > 0 ? Tasks.Follower(slot) : -1));
        }
    }

    private GanttLink CreateLink(GanttDependency dependency, long position)
    {
        order = Math.Max(order, position + 1);
        return new GanttLink(dependency, position, Tasks.SlotOf(dependency.PredecessorId), Tasks.SlotOf(dependency.SuccessorId));
    }

    private void Log(GanttLink link)
    {
        linked.Add((link.Order, link));
        suspects.Add(link.To);
    }

    private void Enter(int parent)
    {
        if ((parent != TaskTable.Root) && (Tasks[parent].Children.Count == 1))
        {
            TaskGraph.Open(Tasks, parent);
        }
    }

    private void Leave(int parent)
    {
        if ((parent != TaskTable.Root) && !Tasks[parent].IsGroup)
        {
            Recount(parent);
            suspects.Add(parent);
        }
    }

    private void Recount(int slot) => Tasks.SetTotals(slot, TaskTotals.Of(WorkAt(slot), Tasks[slot].Task));

    private void MarkAssigned(int slot)
    {
        if (!Tasks[slot].Task.Assignments.IsEmpty)
        {
            assigned.Add(slot);
        }
    }

    private void Collect(int slot, HashSet<int> leaves, HashSet<int> seen)
    {
        var open = new Stack<int>([slot]);
        while (open.TryPop(out var current))
        {
            if ((Tasks.At(current) is not { } node) || !seen.Add(current))
            {
                continue;
            }

            if (!node.IsGroup)
            {
                leaves.Add(current);
                continue;
            }

            foreach (var child in node.Children.Items)
            {
                open.Push(child);
            }
        }
    }
}
