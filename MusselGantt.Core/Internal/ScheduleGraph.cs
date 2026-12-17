namespace MusselGantt.Internal;

internal sealed class ScheduleGraph
{
    private readonly TaskTable tasks;

    private readonly List<int>?[] edges;

    public ScheduleGraph(TaskTable tasks, IEnumerable<GanttDependency> dependencies)
    {
        this.tasks = tasks;
        edges = new List<int>?[2 * tasks.Numbers.Count];
        foreach (var slot in tasks.Subtree(TaskTable.Root).Skip(1))
        {
            var parent = tasks[slot].Parent;
            if (parent != TaskTable.Root)
            {
                Add(Out(slot), Out(parent));
                Add(TaskGraph.In(parent), TaskGraph.In(slot));
            }
        }

        foreach (var dependency in dependencies)
        {
            var (from, to) = EdgeOf(dependency);
            Add(from, to);
        }
    }

    public (int From, int To) EdgeOf(GanttDependency dependency) => (Out(tasks.SlotOf(dependency.PredecessorId)), TaskGraph.In(tasks.SlotOf(dependency.SuccessorId)));

    public void Add(int from, int to) => (edges[from] ??= []).Add(to);

    public bool Reaches(int from, int to, int[] component)
    {
        var area = component[from];
        var seen = new HashSet<int> { from };
        var stack = new Stack<int>();
        stack.Push(from);
        while (stack.TryPop(out var node))
        {
            if (node == to)
            {
                return true;
            }

            foreach (var next in edges[node] ?? [])
            {
                if ((component[next] == area) && seen.Add(next))
                {
                    stack.Push(next);
                }
            }
        }

        return false;
    }

    public int[] Components(out int[] sizes)
    {
        var count = edges.Length;
        var order = new int[count];
        Array.Fill(order, -1);
        var low = new int[count];
        var onStack = new bool[count];
        var component = new int[count];
        var stack = new Stack<int>();
        var work = new Stack<(int Node, int Edge)>();
        var counter = 0;
        var found = new List<int>();
        for (var start = 0; start < count; start++)
        {
            if (order[start] >= 0)
            {
                continue;
            }

            Enter(start);
            while (work.Count > 0)
            {
                var (node, edge) = work.Pop();
                var next = edges[node];
                if ((next is not null) && (edge < next.Count))
                {
                    work.Push((node, edge + 1));
                    var target = next[edge];
                    if (order[target] < 0)
                    {
                        Enter(target);
                    }
                    else if (onStack[target])
                    {
                        low[node] = Math.Min(low[node], order[target]);
                    }

                    continue;
                }

                if (work.Count > 0)
                {
                    var parent = work.Peek().Node;
                    low[parent] = Math.Min(low[parent], low[node]);
                }

                if (low[node] != order[node])
                {
                    continue;
                }

                var size = 0;
                int member;
                do
                {
                    member = stack.Pop();
                    onStack[member] = false;
                    component[member] = found.Count;
                    size++;
                }
                while (member != node);

                found.Add(size);
            }
        }

        sizes = [.. found];
        return component;

        void Enter(int node)
        {
            order[node] = counter;
            low[node] = counter;
            counter++;
            stack.Push(node);
            onStack[node] = true;
            work.Push((node, 0));
        }
    }

    private int Out(int slot) => tasks[slot].IsGroup ? (slot << 1) | 1 : slot << 1;
}
