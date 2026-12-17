namespace MusselGantt.Internal;

internal sealed class TaskTable
{
    public const int Root = 0;

    private const int PageBits = 7;

    private const int PageMask = (1 << PageBits) - 1;

    private static readonly GanttTask Project = new() { Id = string.Empty, Start = default, Finish = default };

    private Page[] pages;

    private object token = new();

    private bool shared;

    private long serial;

    public TaskTable()
    {
        Numbers = new TaskNumbers();
        pages = [new Page(token, new TaskNode?[PageMask + 1])];
        pages[0].Nodes[Root] = new TaskNode(token, Project, -1, -1) { In = Rank.First, Out = Rank.Last };
        IsRanked = true;
    }

    private TaskTable(TaskTable source)
    {
        Numbers = source.Numbers;
        IsRanked = source.IsRanked;
        pages = source.pages;
        serial = source.serial;
        shared = true;
    }

    public TaskNumbers Numbers { get; set; }

    public int Count => this[Root].Size - 1;

    public bool IsRanked { get; set; }

    public TaskNode this[int slot] => pages[slot >> PageBits].Nodes[slot & PageMask]!;

    public TaskTable Fork()
    {
        token = new object();
        shared = true;
        return new TaskTable(this);
    }

    public long NextSerial() => ++serial;

    public TaskNode? At(int slot) => (slot >= 0) && (slot >> PageBits < pages.Length) ? pages[slot >> PageBits].Nodes[slot & PageMask] : null;

    public int SlotOf(string id) => Numbers.TryGet(id, out var slot) && (At(slot) is not null) ? slot : -1;

    public TaskNode? Find(string id) => Numbers.TryGet(id, out var slot) ? At(slot) : null;

    public TaskNode Edit(int slot)
    {
        var nodes = EditPage(slot >> PageBits);
        return nodes[slot & PageMask] = nodes[slot & PageMask]!.For(token);
    }

    public int Add(GanttTask task, int parent, int index)
    {
        var slot = Numbers.Take(task.Id);
        EditPage(slot >> PageBits)[slot & PageMask] = new TaskNode(token, task, parent, this[parent].Level + 1);
        Attach(slot, parent, index);
        return slot;
    }

    public void Move(int slot, int parent, int index)
    {
        Detach(slot);
        Edit(slot).Parent = parent;
        var step = this[parent].Level + 1 - this[slot].Level;
        if (step != 0)
        {
            foreach (var member in Subtree(slot))
            {
                Edit(member).Level += step;
            }
        }

        Attach(slot, parent, index);
    }

    public void Reorder(int slot, int index)
    {
        var owner = Edit(this[slot].Parent);
        owner.Children = owner.Children.For(token);
        owner.Children.RemoveAt(owner.Children.Items.IndexOf(slot));
        owner.Children.Insert(index, slot);
    }

    public void Remove(int slot)
    {
        Detach(slot);
        foreach (var member in Subtree(slot))
        {
            EditPage(member >> PageBits)[member & PageMask] = null;
        }
    }

    public void Write(int slot, GanttTask task)
    {
        var node = Edit(slot);
        var original = node.Task;
        node.Task = task;
        if ((task.Start != original.Start) || (task.Finish != original.Finish))
        {
            var owner = Edit(node.Parent);
            owner.Span = owner.Span.Moved(original, task);
        }
    }

    public void SetTotals(int slot, TaskTotals totals)
    {
        var change = totals - this[slot].Totals;
        if (change != default)
        {
            Climb(slot, 0, change);
        }
    }

    public TaskSpan Tighten(int slot)
    {
        var node = this[slot];
        if (!node.Span.IsLoose)
        {
            return node.Span;
        }

        var children = node.Children.Items;
        var span = children.IsEmpty ? default : TaskSpan.Of(this[children[0]].Task);
        foreach (var child in children)
        {
            span = span.With(this[child].Task);
        }

        Edit(slot).Span = span;
        return span;
    }

    public bool IsDescendant(int slot, int ancestor)
    {
        for (var current = this[slot].Parent; current > Root; current = this[current].Parent)
        {
            if (current == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    public List<int> Subtree(int slot)
    {
        var result = new List<int>(this[slot].Size);
        var stack = new Stack<int>();
        stack.Push(slot);
        while (stack.TryPop(out var current))
        {
            result.Add(current);
            var children = this[current].Children;
            for (var i = children.Count - 1; i >= 0; i--)
            {
                stack.Push(children[i]);
            }
        }

        return result;
    }

    public List<int> Differing(TaskTable other)
    {
        var result = new List<int>();
        for (var page = 0; page < Math.Max(pages.Length, other.pages.Length); page++)
        {
            var nodes = page < pages.Length ? pages[page].Nodes : null;
            var others = page < other.pages.Length ? other.pages[page].Nodes : null;
            for (var i = 0; !ReferenceEquals(nodes, others) && (i <= PageMask); i++)
            {
                if (!ReferenceEquals(nodes?[i], others?[i]))
                {
                    result.Add((page << PageBits) | i);
                }
            }
        }

        return result;
    }

    public int Follower(int slot)
    {
        for (var current = slot; current != Root; current = this[current].Parent)
        {
            var siblings = this[this[current].Parent].Children.Items;
            if (siblings[^1] != current)
            {
                return siblings[siblings.IndexOf(current) + 1];
            }
        }

        return -1;
    }

    public GanttLink? LinkOf(GanttDependencyKey key)
    {
        var from = SlotOf(key.PredecessorId);
        var to = SlotOf(key.SuccessorId);
        if ((from < 0) || (to < 0))
        {
            return null;
        }

        var outgoing = this[from].Outgoing;
        var incoming = this[to].Incoming;
        foreach (var link in (outgoing.Count < incoming.Count ? outgoing : incoming).Items)
        {
            if ((link.From == from) && (link.To == to))
            {
                return link;
            }
        }

        return null;
    }

    public void AddLink(GanttLink link)
    {
        var from = Edit(link.From);
        from.Outgoing = Added(from.Outgoing, link);
        var to = Edit(link.To);
        to.Incoming = Added(to.Incoming, link);
    }

    public void RemoveLink(GanttLink link)
    {
        var from = Edit(link.From);
        from.Outgoing = from.Outgoing.For(token);
        from.Outgoing.RemoveAt(from.Outgoing.Items.IndexOf(link));
        var to = Edit(link.To);
        to.Incoming = to.Incoming.For(token);
        to.Incoming.RemoveAt(to.Incoming.Items.IndexOf(link));
    }

    private NodeList<GanttLink> Added(NodeList<GanttLink> source, GanttLink link)
    {
        var links = source.For(token);
        var index = links.Count;
        while ((index > 0) && (links[index - 1].Order > link.Order))
        {
            index--;
        }

        links.Insert(index, link);
        return links;
    }

    private void Attach(int slot, int parent, int index)
    {
        var node = this[slot];
        if ((parent != Root) && !this[parent].IsGroup)
        {
            SetTotals(parent, default);
            Edit(parent).Forget();
        }

        var owner = Edit(parent);
        owner.Span = owner.IsGroup ? owner.Span.With(node.Task) : TaskSpan.Of(node.Task);
        owner.Children = owner.Children.For(token);
        owner.Children.Insert(index, slot);
        Climb(parent, node.Size, node.Totals);
    }

    private void Detach(int slot)
    {
        var node = this[slot];
        var owner = Edit(node.Parent);
        owner.Span = owner.Span.Without(node.Task);
        owner.Children = owner.Children.For(token);
        owner.Children.RemoveAt(owner.Children.Items.IndexOf(slot));
        Climb(node.Parent, -node.Size, default(TaskTotals) - node.Totals);
        if ((node.Parent != Root) && !owner.IsGroup)
        {
            owner.Out = default;
            owner.Forget();
        }
    }

    private void Climb(int slot, int size, TaskTotals totals)
    {
        for (var current = slot; current >= Root; current = this[current].Parent)
        {
            var node = Edit(current);
            node.Size += size;
            node.Totals += totals;
            node.Violated = size == 0 ? node.Violated : null;
        }
    }

    private TaskNode?[] EditPage(int index)
    {
        if (index >= pages.Length)
        {
            var count = pages.Length;
            Array.Resize(ref pages, Math.Max(index + 1, shared ? count + 1 : count * 2));
            for (var i = count; i < pages.Length; i++)
            {
                pages[i] = new Page(token, new TaskNode?[PageMask + 1]);
            }

            shared = false;
        }
        else if (shared)
        {
            pages = [.. pages];
            shared = false;
        }

        if (!ReferenceEquals(pages[index].Owner, token))
        {
            pages[index] = new Page(token, [.. pages[index].Nodes]);
        }

        return pages[index].Nodes;
    }

    private readonly record struct Page(object Owner, TaskNode?[] Nodes);
}
