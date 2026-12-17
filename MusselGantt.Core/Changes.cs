namespace MusselGantt;

using System.Collections.Immutable;

using MusselGantt.Internal;

public sealed record GanttWriteOptions
{
    public object? Tag { get; init; }

    public GanttHistoryMode History { get; init; }
}

public readonly record struct GanttIdChange(string OldId, string NewId);

public sealed class GanttChangedEventArgs : EventArgs
{
    private readonly Dictionary<string, GanttChangeParts> taskParts;

    private readonly Dictionary<GanttDependencyKey, GanttChangeParts> dependencyParts;

    private readonly Dictionary<string, GanttChangeParts> resourceParts;

    internal GanttChangedEventArgs(GanttSnapshot before, GanttSnapshot after, GanttChangeOrigin origin, object? tag, ChangeSet changes)
    {
        Before = before;
        After = after;
        Origin = origin;
        Tag = tag;
        AddedTasks = [.. changes.Tasks.Added];
        DeletedTasks = [.. changes.Tasks.Deleted];
        taskParts = changes.Tasks.Parts();
        UpdatedTasks = [.. taskParts.Keys];
        AddedDependencies = [.. changes.Dependencies.Added];
        DeletedDependencies = [.. changes.Dependencies.Deleted];
        dependencyParts = changes.Dependencies.Parts();
        UpdatedDependencies = [.. dependencyParts.Keys];
        AddedResources = [.. changes.Resources.Added];
        DeletedResources = [.. changes.Resources.Deleted];
        resourceParts = changes.Resources.Parts();
        UpdatedResources = [.. resourceParts.Keys];
        CalendarChanged = changes.CalendarChanged;
        StatusDateChanged = changes.StatusDateChanged;
    }

    public GanttSnapshot Before { get; }

    public GanttSnapshot After { get; }

    public GanttChangeOrigin Origin { get; }

    public object? Tag { get; }

    public ImmutableArray<string> AddedTasks { get; }

    public ImmutableArray<string> DeletedTasks { get; }

    public ImmutableArray<string> UpdatedTasks { get; }

    public ImmutableArray<GanttDependencyKey> AddedDependencies { get; }

    public ImmutableArray<GanttDependencyKey> DeletedDependencies { get; }

    public ImmutableArray<GanttDependencyKey> UpdatedDependencies { get; }

    public ImmutableArray<string> AddedResources { get; }

    public ImmutableArray<string> DeletedResources { get; }

    public ImmutableArray<string> UpdatedResources { get; }

    public bool CalendarChanged { get; }

    public bool StatusDateChanged { get; }

    public bool IsReset { get; init; }

    public ImmutableArray<GanttIdChange> RenamedTasks { get; init; } = [];

    public ImmutableArray<GanttIdChange> RenamedResources { get; init; } = [];

    public GanttChangeParts GetTaskChanges(string id) => taskParts.GetValueOrDefault(id);

    public GanttChangeParts GetDependencyChanges(GanttDependencyKey key) => dependencyParts.GetValueOrDefault(key);

    public GanttChangeParts GetResourceChanges(string id) => resourceParts.GetValueOrDefault(id);
}

public sealed class GanttException : Exception
{
    public GanttException()
    {
    }

    public GanttException(string message)
        : base(message)
    {
    }

    public GanttException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal GanttReason? Reason { get; init; }
}
