namespace MusselGantt;

using System.Collections.Immutable;

using MusselGantt.Internal;

public sealed class GanttSnapshot : IElementReader
{
    private const int SpareNumbers = 1024;

    private SnapshotIndex? index;

    internal GanttSnapshot(
        long version,
        ImmutableArray<GanttTask> tasks,
        ImmutableArray<GanttDependency> dependencies,
        ImmutableArray<GanttResource> resources,
        CalendarIndex calendars,
        DateTime? statusDate,
        SnapshotIndex? index = null)
    {
        Version = version;
        Tasks = tasks;
        Dependencies = dependencies;
        Resources = resources;
        CalendarIndex = calendars;
        StatusDate = statusDate;
        this.index = index;
    }

    public long Version { get; }

    public ImmutableArray<GanttTask> Tasks { get; }

    public ImmutableArray<GanttDependency> Dependencies { get; }

    public ImmutableArray<GanttResource> Resources { get; }

    public GanttCalendar Calendar => CalendarIndex.Project;

    public ImmutableArray<GanttCalendar> Calendars => CalendarIndex.List;

    public DateTime? StatusDate { get; }

    public ImmutableArray<GanttTask> TopLevel => Index.TopLevel;

    public DateTime? Start => Tasks.IsEmpty ? null : Index.Tasks[TaskTable.Root].Span.Start;

    public DateTime? Finish => Tasks.IsEmpty ? null : Index.Tasks[TaskTable.Root].Span.Finish;

    public int Progress => Index.Tasks[TaskTable.Root].Totals.Progress;

    public ImmutableArray<GanttViolation> Violations => Index.Violations;

    internal static GanttSnapshot Empty { get; } = new(0, [], [], [], CalendarIndex.Default, null);

    internal CalendarIndex CalendarIndex { get; }

    internal WorkCalendar Work => CalendarIndex.ProjectWork;

    internal SnapshotIndex Index => index ??= SnapshotIndex.Of(Tasks, Dependencies, Resources, CalendarIndex);

    internal bool IsSparse => Index.Tasks.Numbers.Count > (2 * Tasks.Length) + SpareNumbers;

    internal bool HasGroups => Index.Tasks[TaskTable.Root].Children.Count < Tasks.Length;

    public GanttTask? Find(string id) => Index.Tasks.Find(id)?.Task;

    public bool Contains(string id) => Index.Tasks.Find(id) is not null;

    public GanttTask? GetParent(string id) => Index.Tasks.Find(id) is { Parent: > TaskTable.Root and var parent } ? Index.Tasks[parent].Task : null;

    public ImmutableArray<GanttTask> GetChildren(string id) => Index.Tasks.SlotOf(id) is >= 0 and var slot ? Index.ChildrenOf(slot) : [];

    public bool HasChildren(string id) => Index.Tasks.Find(id) is { IsGroup: true };

    public ImmutableArray<GanttTask> GetAncestors(string id)
    {
        var builder = ImmutableArray.CreateBuilder<GanttTask>();
        for (var parent = Index.Tasks.Find(id)?.Parent ?? TaskTable.Root; parent != TaskTable.Root; parent = Index.Tasks[parent].Parent)
        {
            builder.Add(Index.Tasks[parent].Task);
        }

        return builder.ToImmutable();
    }

    public ImmutableArray<GanttTask> GetDescendants(string id) => RowOf(id) is >= 0 and var row ? Tasks.Slice(row + 1, SizeAt(row) - 1) : [];

    public int GetLevel(string id) => Index.Tasks.Find(id)?.Level ?? -1;

    public int GetRowNumber(string id) => RowOf(id) + 1;

    public string? GetWbsNumber(string id) => Index.Tasks.SlotOf(id) is >= 0 and var slot ? Index.WbsOf(slot) : null;

    public GanttTask? FindByRowNumber(int number) => (number >= 1) && (number <= Tasks.Length) ? Tasks[number - 1] : null;

    public GanttTask? FindByWbsNumber(string number) => Index.FindWbs(number) is >= 0 and var slot ? Index.Tasks[slot].Task : null;

    public double GetDuration(string id) => RowOf(id) is >= 0 and var row ? DurationAt(row) : 0;

    public TimeSpan GetWorkingTime(string id) => (Find(id) is { Kind: GanttTaskKind.Task } task) ? WorkOf(task).WorkingTime(task.Start, task.Finish) : TimeSpan.Zero;

    public GanttTaskStatus GetStatus(string id) => Find(id)?.Progress switch
    {
        null or 0 => GanttTaskStatus.NotStarted,
        100 => GanttTaskStatus.Completed,
        _ => GanttTaskStatus.InProgress
    };

    public GanttDependency? FindDependency(string predecessorId, string successorId) =>
        Index.Tasks.LinkOf(new GanttDependencyKey(predecessorId, successorId))?.Dependency;

    public ImmutableArray<GanttDependency> GetPredecessors(string id) => Index.Tasks.Find(id) is { } node ? DependenciesOf(node.Incoming.Items) : [];

    public ImmutableArray<GanttDependency> GetSuccessors(string id) => Index.Tasks.Find(id) is { } node ? DependenciesOf(node.Outgoing.Items) : [];

    public ImmutableArray<GanttViolation> GetTaskViolations(string taskId) => Index.Tasks.SlotOf(taskId) is >= 0 and var slot ? Index.ViolationsOf(slot) : [];

    public GanttScheduleStatus GetScheduleStatus(string taskId, DateTime asOf) =>
        RowOf(taskId) is >= 0 and var row ? ScheduleAt(row, asOf) : ScheduleRules.OnSchedule;

    public GanttScheduleStatus GetScheduleStatus(DateTime asOf) =>
        (Start is { } start) && (Finish is { } finish) ? ScheduleRules.Schedule(Work, start, finish, Work.Days(start, finish), false, Progress, asOf) : ScheduleRules.OnSchedule;

    public GanttTaskPath GetTaskPath(string taskId) => RowOf(taskId) is >= 0 and var row ? TaskPaths.Find(this, row) : GanttTaskPath.Empty;

    public GanttCriticalPath GetCriticalPath(int slackLimit, bool multipleCriticalPaths) => CriticalPaths.Find(this, slackLimit, multipleCriticalPaths);

    public ImmutableArray<GanttTask> GetLateTasks(DateTime asOf)
    {
        var builder = ImmutableArray.CreateBuilder<GanttTask>();
        for (var row = 0; row < Tasks.Length; row++)
        {
            if (ScheduleAt(row, asOf).State == GanttScheduleState.Late)
            {
                builder.Add(Tasks[row]);
            }
        }

        return builder.ToImmutable();
    }

    public ImmutableArray<GanttTask> GetMissedDeadlines() => [.. Tasks.Where(x => (x.Deadline is { } deadline) && (WorkOf(x).Compare(x.Finish, deadline) > 0))];

    public GanttBaselineComparison CompareWith(GanttSnapshot baseline) => new(this, baseline);

    public GanttResource? FindResource(string id) => Index.Resources.Find(id);

    public GanttCalendar? FindCalendar(string id) => CalendarIndex.Find(id);

    public ImmutableArray<GanttResource> GetAssignedResources(string taskId) =>
        Find(taskId) is { } task ? [.. task.Assignments.Select(x => FindResource(x.ResourceId)).OfType<GanttResource>()] : [];

    public ImmutableArray<GanttTask> GetAssignedTasks(string resourceId)
    {
        var slots = Index.AssignedTo(resourceId);
        var builder = ImmutableArray.CreateBuilder<GanttTask>(slots.Length);
        foreach (var slot in slots)
        {
            builder.Add(Index.Tasks[slot].Task);
        }

        return builder.MoveToImmutable();
    }

    public ImmutableArray<GanttResource> GetChildResources(string id) => Index.Resources.ChildrenOf(id);

    public GanttResourceLoad GetResourceLoad(string resourceId, DateTime start, DateTime end) => ResourceLoads.Of(this, resourceId, start, end);

    public ImmutableDictionary<string, GanttTaskColor> GetColors(GanttColorMode mode, int autoLevel, int paletteSize) =>
        new GanttColors(this, new ColorOptions(mode, autoLevel, paletteSize)).ToDictionary();

    public ImmutableDictionary<string, GanttTaskColor> GetResourceColors(int paletteSize) => GanttColors.ResourceColors(this, paletteSize);

    public bool IsWorkingDay(DateOnly date) => Work.IsWorking(date);

    public GanttCalendarDay? GetDay(DateOnly date) => Work.FindDay(date);

    public DateOnly AddWorkingDays(DateOnly date, int days) => Work.Add(date, days);

    public int CountWorkingDays(DateOnly from, DateOnly to) => Work.Count(from, to);

    public DateOnly GetNextWorkingDay(DateOnly date) => Work.Add(date, 1);

    public DateOnly GetPreviousWorkingDay(DateOnly date) => Work.Add(date, -1);

    internal bool IsViolated(GanttLink link) => Index.IsViolated(link);

    internal int RowOf(string id) => RowOf(Index.Tasks.SlotOf(id));

    internal int RowOf(int slot) => Index.Rows.RowOf(slot);

    internal ReadOnlySpan<GanttLink> IncomingAt(int row) => NodeAt(row).Incoming.Items;

    internal ReadOnlySpan<GanttLink> OutgoingAt(int row) => NodeAt(row).Outgoing.Items;

    internal int ParentAt(int row) => RowOf(NodeAt(row).Parent);

    internal int SizeAt(int row) => NodeAt(row).Size;

    internal int PositionAt(int row) => Index.PositionOf(Index.Rows.SlotAt(row));

    internal int SiblingCountAt(int row) => Index.Tasks[NodeAt(row).Parent].Children.Count;

    internal int SiblingRowAt(int row, int position) => RowOf(Index.Tasks[NodeAt(row).Parent].Children[position - 1]);

    internal int LevelAt(int row) => NodeAt(row).Level;

    internal double DurationAt(int row) => ScheduleRules.Duration(WorkAt(row), Tasks[row]);

    internal WorkCalendar WorkOf(GanttTask task) => CalendarIndex.WorkOf(task, HasChildren(task.Id), Index.Resources.ById);

    internal WorkCalendar WorkAt(int row) => Index.WorkAt(Index.Rows.SlotAt(row));

    internal List<(int Row, int Units)> AssignedRowsOf(string resourceId)
    {
        var result = new List<(int Row, int Units)>();
        foreach (var slot in Index.AssignedTo(resourceId))
        {
            var node = Index.Tasks[slot];
            if (!node.IsGroup)
            {
                result.Add((RowOf(slot), node.Task.Assignments.First(x => String.Equals(x.ResourceId, resourceId, StringComparison.Ordinal)).Units));
            }
        }

        return result;
    }

    internal bool HasAssignedRows(string resourceId)
    {
        foreach (var slot in Index.AssignedTo(resourceId))
        {
            if (!Index.Tasks[slot].IsGroup)
            {
                return true;
            }
        }

        return false;
    }

    internal bool HasChildResources(string id) => !Index.Resources.ChildrenOf(id).IsEmpty;

    internal WorkCalendar LagWorkOf(GanttTask task) => HasChildren(task.Id) ? Work : CalendarIndex.Of(task.CalendarId);

    internal GanttScheduleStatus ScheduleAt(int row, DateTime asOf)
    {
        var task = Tasks[row];
        return ScheduleRules.Schedule(WorkAt(row), task.Start, task.Finish, DurationAt(row), task.Kind == GanttTaskKind.Milestone, task.Progress, asOf);
    }

    internal List<int>? DifferingFrom(GanttSnapshot other) =>
        ReferenceEquals(Index.Tasks.Numbers, other.Index.Tasks.Numbers) ? Index.Tasks.Differing(other.Index.Tasks) : null;

    internal GanttSnapshot WithVersion(long version) => new(version, Tasks, Dependencies, Resources, CalendarIndex, StatusDate, index);

    internal GanttSnapshot Compacted() =>
        new(Version, Tasks, Dependencies, Resources, CalendarIndex, StatusDate, SnapshotIndex.Of(Tasks, Dependencies, Resources, CalendarIndex, Index.Links));

    private static ImmutableArray<GanttDependency> DependenciesOf(ReadOnlySpan<GanttLink> links)
    {
        var builder = ImmutableArray.CreateBuilder<GanttDependency>(links.Length);
        foreach (var link in links)
        {
            builder.Add(link.Dependency);
        }

        return builder.MoveToImmutable();
    }

    internal TaskNode NodeAt(int row) => Index.Tasks[Index.Rows.SlotAt(row)];
}
