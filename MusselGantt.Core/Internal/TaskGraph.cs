namespace MusselGantt.Internal;

internal sealed class TaskGraph
{
    private const long Spacing = 1L << 40;

    private const long GroupStep = 1L << 32;

    private const long Step = 1L << 24;

    private readonly TaskTable tasks;

    private readonly HashSet<int> entering;

    private readonly HashSet<int> leaving;

    private readonly HashSet<int> emptied = [];

    public TaskGraph(TaskTable tasks)
        : this(tasks, [])
    {
    }

    private TaskGraph(TaskTable tasks, IReadOnlyCollection<int> roots)
    {
        this.tasks = tasks;
        entering = [.. roots];
        leaving = [.. roots];
    }

    public GanttLink? Skipped { get; init; }

    public static TaskGraph Without(TaskTable tasks, IReadOnlyCollection<int> roots)
    {
        var graph = new TaskGraph(tasks, roots);
        foreach (var siblings in roots.GroupBy(x => tasks[x].Parent))
        {
            if (siblings.Count() == tasks[siblings.Key].Children.Count)
            {
                graph.emptied.Add(siblings.Key);
            }
        }

        return graph;
    }

    public static int In(int slot) => slot << 1;

    public static int SlotOf(int node) => node >> 1;

    public static bool IsOut(int node) => (node & 1) != 0;

    public static bool Arrange(TaskTable tasks)
    {
        var graph = new TaskGraph(tasks);
        var order = graph.Order();
        if (order is null)
        {
            return false;
        }

        var spacing = Math.Min(Spacing, Int64.MaxValue / (order.Count + 2));
        for (var i = 0; i < order.Count; i++)
        {
            graph.SetRank(order[i], new Rank(spacing * (i + 1), 0));
        }

        tasks.IsRanked = true;
        return true;
    }

    public static IEnumerable<int> Backward(TaskTable tasks)
    {
        var order = new TaskGraph(tasks).Order() ?? [];
        for (var i = order.Count - 1; i >= 0; i--)
        {
            if (!IsOut(order[i]))
            {
                yield return SlotOf(order[i]);
            }
        }
    }

    public static bool Connect(TaskTable tasks, GanttLink link)
    {
        var graph = new TaskGraph(tasks);
        return graph.Connect(graph.Out(link.From), In(link.To));
    }

    public static bool Join(TaskTable tasks, IReadOnlyCollection<int> roots)
    {
        if (!tasks.IsRanked)
        {
            return Arrange(tasks);
        }

        var graph = new TaskGraph(tasks, roots);
        foreach (var root in roots)
        {
            var parent = tasks[root].Parent;
            if (parent == TaskTable.Root)
            {
                continue;
            }

            if (!graph.Connect(In(parent), In(root)))
            {
                return false;
            }

            graph.entering.Remove(root);
            if (!graph.Connect(graph.Out(root), graph.Out(parent)))
            {
                return false;
            }

            graph.leaving.Remove(root);
        }

        return true;
    }

    public static void Place(TaskTable tasks, int slot, int index)
    {
        if (!tasks.IsRanked)
        {
            return;
        }

        var parent = tasks[tasks[slot].Parent];
        var lower = parent.In.Label;
        if (index > 0)
        {
            var previous = tasks[parent.Children[index - 1]];
            lower = (previous.IsGroup ? previous.Out : previous.In).Label;
        }

        var gap = parent.Out.Label - lower;
        if (gap < 1)
        {
            tasks.IsRanked = false;
            return;
        }

        tasks.Edit(slot).In = new Rank(lower + Math.Min(gap / 2, Step), tasks.NextSerial());
    }

    public static void Open(TaskTable tasks, int slot)
    {
        if (!tasks.IsRanked)
        {
            return;
        }

        var node = tasks[slot];
        var upper = tasks[node.Parent].Out.Label;
        foreach (var link in node.Outgoing.Items)
        {
            upper = Math.Min(upper, tasks[link.To].In.Label);
        }

        var gap = upper - node.In.Label;
        if (gap < 2)
        {
            tasks.IsRanked = false;
            return;
        }

        tasks.Edit(slot).Out = new Rank(node.In.Label + Math.Min(gap / 2, GroupStep), tasks.NextSerial());
    }

    public int Out(int slot) => IsGroup(slot) ? (slot << 1) | 1 : slot << 1;

    public Rank RankOf(int node) => IsOut(node) ? tasks[SlotOf(node)].Out : tasks[SlotOf(node)].In;

    public int NextCount(int node)
    {
        var slot = SlotOf(node);
        return !IsOut(node) && IsGroup(slot) ? tasks[slot].Children.Count : tasks[slot].Outgoing.Count + 1;
    }

    public int Next(int node, int index)
    {
        var slot = SlotOf(node);
        var task = tasks[slot];
        if (!IsOut(node) && IsGroup(slot))
        {
            var child = task.Children[index];
            return entering.Contains(child) ? -1 : In(child);
        }

        if (index == 0)
        {
            return (task.Parent == TaskTable.Root) || leaving.Contains(slot) ? -1 : Out(task.Parent);
        }

        var link = task.Outgoing[index - 1];
        return ReferenceEquals(link, Skipped) ? -1 : In(link.To);
    }

    public int PreviousCount(int node)
    {
        var task = tasks[SlotOf(node)];
        return IsOut(node) ? task.Children.Count : task.Incoming.Count + 1;
    }

    public int Previous(int node, int index)
    {
        var slot = SlotOf(node);
        var task = tasks[slot];
        if (IsOut(node))
        {
            var child = task.Children[index];
            return leaving.Contains(child) ? -1 : Out(child);
        }

        if (index == 0)
        {
            return (task.Parent == TaskTable.Root) || entering.Contains(slot) ? -1 : In(task.Parent);
        }

        var link = task.Incoming[index - 1];
        return ReferenceEquals(link, Skipped) ? -1 : Out(link.From);
    }

    public HashSet<int> Reach(IEnumerable<int> starts, bool forward)
    {
        HashSet<int> seen = [.. starts];
        var open = new Stack<int>(seen);
        while (open.TryPop(out var node))
        {
            var count = forward ? NextCount(node) : PreviousCount(node);
            for (var i = 0; i < count; i++)
            {
                var other = forward ? Next(node, i) : Previous(node, i);
                if ((other >= 0) && seen.Add(other))
                {
                    open.Push(other);
                }
            }
        }

        return seen;
    }

    public bool Reaches(int from, int to)
    {
        if (from == to)
        {
            return true;
        }

        var limit = tasks.IsRanked ? RankOf(to) : Rank.Last;
        if (RankOf(from) > limit)
        {
            return false;
        }

        var search = new Search(this, from, to, true, limit);
        while (search.IsOpen)
        {
            if (!search.Advance())
            {
                return true;
            }
        }

        return false;
    }

    private bool IsGroup(int slot) => tasks[slot].IsGroup && !emptied.Contains(slot);

    private bool Connect(int from, int to)
    {
        var first = RankOf(to);
        var last = RankOf(from);
        if (last < first)
        {
            return true;
        }

        var ahead = new Search(this, to, from, true, last);
        var behind = new Search(this, from, to, false, first);
        while (ahead.IsOpen && behind.IsOpen)
        {
            if (!ahead.Advance() || !behind.Advance())
            {
                return false;
            }
        }

        return (!behind.IsOpen && Fill(behind.Nodes, behind.Edge.Label, first.Label, true)) ||
            (!ahead.IsOpen && Fill(ahead.Nodes, last.Label, ahead.Edge.Label, false)) ||
            Arrange(tasks);
    }

    private bool Fill(HashSet<int> nodes, long lower, long upper, bool high)
    {
        var gap = upper - lower;
        if (gap < 1)
        {
            return false;
        }

        int[] sorted = [.. nodes];
        Array.Sort(sorted, (x, y) => RankOf(x).CompareTo(RankOf(y)));
        var step = Math.Min(gap / (sorted.Length + 1), Step);
        var start = high && (step > 0) ? upper - (step * (sorted.Length + 1)) : lower;
        for (var i = 0; i < sorted.Length; i++)
        {
            SetRank(sorted[i], new Rank(start + (step * (i + 1)), tasks.NextSerial()));
        }

        return true;
    }

    private void SetRank(int node, Rank rank)
    {
        var task = tasks.Edit(SlotOf(node));
        if (IsOut(node))
        {
            task.Out = rank;
        }
        else
        {
            task.In = rank;
        }
    }

    private List<int>? Order()
    {
        var order = new List<int>(2 * tasks.Count);
        var states = new byte[2 * tasks.Numbers.Count];
        var path = new Stack<(int Node, int Index)>();
        foreach (var start in Nodes())
        {
            if (states[start] != 0)
            {
                continue;
            }

            states[start] = 1;
            path.Push((start, 0));
            while (path.TryPop(out var top))
            {
                var (node, index) = top;
                var count = PreviousCount(node);
                var pending = -1;
                while ((index < count) && (pending < 0))
                {
                    var previous = Previous(node, index++);
                    pending = (previous >= 0) && (states[previous] != 2) ? previous : -1;
                }

                if (pending < 0)
                {
                    states[node] = 2;
                    order.Add(node);
                    continue;
                }

                if (states[pending] == 1)
                {
                    return null;
                }

                states[pending] = 1;
                path.Push((node, index));
                path.Push((pending, 0));
            }
        }

        return order;
    }

    private IEnumerable<int> Nodes()
    {
        var stack = new Stack<int>();
        Push(stack, TaskTable.Root);
        while (stack.TryPop(out var node))
        {
            yield return node;
            if (!IsOut(node) && IsGroup(SlotOf(node)))
            {
                stack.Push(node | 1);
                Push(stack, SlotOf(node));
            }
        }
    }

    private void Push(Stack<int> stack, int parent)
    {
        var children = tasks[parent].Children;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            stack.Push(In(children[i]));
        }
    }

    private sealed class Search(TaskGraph graph, int start, int target, bool forward, Rank limit)
    {
        private readonly Stack<int> open = new([start]);

        public HashSet<int> Nodes { get; } = [start];

        public Rank Edge { get; private set; } = forward ? Rank.Last : Rank.First;

        public bool IsOpen => open.Count > 0;

        public bool Advance()
        {
            var node = open.Pop();
            var count = forward ? graph.NextCount(node) : graph.PreviousCount(node);
            for (var i = 0; i < count; i++)
            {
                var other = forward ? graph.Next(node, i) : graph.Previous(node, i);
                if ((other < 0) || Nodes.Contains(other))
                {
                    continue;
                }

                if (other == target)
                {
                    return false;
                }

                var rank = graph.RankOf(other);
                if (forward ? rank > limit : rank < limit)
                {
                    Edge = forward ? (rank < Edge ? rank : Edge) : (rank > Edge ? rank : Edge);
                    continue;
                }

                Nodes.Add(other);
                open.Push(other);
            }

            return true;
        }
    }
}
