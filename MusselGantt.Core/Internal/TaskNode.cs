namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal readonly record struct Rank(long Label, long Serial) : IComparable<Rank>
{
    public static Rank First { get; } = new(0, 0);

    public static Rank Last { get; } = new(Int64.MaxValue, Int64.MaxValue);

    public static bool operator <(Rank x, Rank y) => x.CompareTo(y) < 0;

    public static bool operator >(Rank x, Rank y) => x.CompareTo(y) > 0;

    public static bool operator <=(Rank x, Rank y) => x.CompareTo(y) <= 0;

    public static bool operator >=(Rank x, Rank y) => x.CompareTo(y) >= 0;

    public int CompareTo(Rank other) => Label != other.Label ? Label.CompareTo(other.Label) : Serial.CompareTo(other.Serial);
}

internal readonly record struct TaskTotals(long Minutes, long Done, int Leaves, int Open)
{
    public int Progress => Minutes > 0 ? (int)(Done / Minutes) : (Leaves > 0) && (Open == 0) ? 100 : 0;

    public static TaskTotals operator +(TaskTotals x, TaskTotals y) => new(x.Minutes + y.Minutes, x.Done + y.Done, x.Leaves + y.Leaves, x.Open + y.Open);

    public static TaskTotals operator -(TaskTotals x, TaskTotals y) => new(x.Minutes - y.Minutes, x.Done - y.Done, x.Leaves - y.Leaves, x.Open - y.Open);

    public static TaskTotals Of(WorkCalendar work, GanttTask task)
    {
        var minutes = task.Kind == GanttTaskKind.Milestone ? 0 : work.Minutes(task.Start, task.Finish);
        return new TaskTotals(minutes, minutes * task.Progress, 1, task.Progress == 100 ? 0 : 1);
    }
}

internal readonly record struct TaskSpan(DateTime Start, DateTime Finish, bool IsLoose)
{
    public static TaskSpan Of(GanttTask task) => new(task.Start, task.Finish, false);

    public TaskSpan With(GanttTask task) =>
        new(task.Start < Start ? task.Start : Start, task.Finish > Finish ? task.Finish : Finish, IsLoose);

    public TaskSpan Without(GanttTask task) => this with { IsLoose = IsLoose || (task.Start == Start) || (task.Finish == Finish) };

    public TaskSpan Moved(GanttTask from, GanttTask to) =>
        With(to) with { IsLoose = IsLoose || ((from.Start == Start) && (to.Start > Start)) || ((from.Finish == Finish) && (to.Finish < Finish)) };
}

internal sealed class GanttLink(GanttDependency dependency, long order, int from, int to)
{
    public GanttDependency Dependency { get; } = dependency;

    public long Order { get; } = order;

    public int From { get; } = from;

    public int To { get; } = to;
}

internal sealed class TaskNode(object owner, GanttTask task, int parent, int level)
{
    private object owner = owner;

    public GanttTask Task { get; set; } = task;

    public int Parent { get; set; } = parent;

    public int Level { get; set; } = level;

    public int Size { get; set; } = 1;

    public NodeList<int> Children { get; set; } = NodeList<int>.Empty;

    public NodeList<GanttLink> Incoming { get; set; } = NodeList<GanttLink>.Empty;

    public NodeList<GanttLink> Outgoing { get; set; } = NodeList<GanttLink>.Empty;

    public Rank In { get; set; }

    public Rank Out { get; set; }

    public TaskSpan Span { get; set; }

    public TaskTotals Totals { get; set; }

    public WorkCalendar? Work { get; set; }

    public ImmutableArray<GanttViolation> Violations { get; set; }

    public GanttDependency[]? Violated { get; set; }

    public bool IsGroup => Children.Count > 0;

    public TaskNode For(object token)
    {
        if (ReferenceEquals(owner, token))
        {
            return this;
        }

        var copy = (TaskNode)MemberwiseClone();
        copy.owner = token;
        return copy;
    }

    public void Forget()
    {
        Work = null;
        Violations = default;
        Violated = null;
    }
}
