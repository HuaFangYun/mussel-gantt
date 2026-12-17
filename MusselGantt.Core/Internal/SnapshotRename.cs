namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

internal interface IRenaming
{
    GanttSnapshot? Map(GanttSnapshot snapshot);

    HistoryStep? Map(HistoryStep step);
}

internal sealed class TaskRenaming(string id, string newId) : IRenaming
{
    private readonly Dictionary<TaskNumbers, TaskNumbers> numbers = new(ReferenceEqualityComparer.Instance);

    public GanttSnapshot? Map(GanttSnapshot snapshot)
    {
        if (!snapshot.Contains(id))
        {
            return snapshot;
        }

        if (snapshot.Contains(newId))
        {
            return null;
        }

        var draft = new SnapshotDraft(snapshot);
        draft.RenameTask(id, Map(draft.Tasks.Numbers), Map, Map);
        return draft.Build(snapshot.Version);
    }

    public HistoryStep? Map(HistoryStep step) =>
        step.Tasks.Any(x => IsUsed(x.Before) || IsUsed(x.After)) || step.Links.Any(x => IsUsed(x.Before) || IsUsed(x.After))
            ? null
            : step with
            {
                Before = step.Before with { Numbers = Map(step.Before.Numbers) },
                After = step.After with { Numbers = Map(step.After.Numbers) },
                Tasks = [.. step.Tasks.Select(x => x with { Before = Map(x.Before), After = Map(x.After) })],
                Links = [.. step.Links.Select(x => x with { Before = Map(x.Before), After = Map(x.After) })],
                Targets = [.. step.Targets.Select(x => Map(x))]
            };

    private bool IsUsed(TaskState? state) => (state is not null) && (Is(state.Task.Id, newId) || Is(state.Task.ParentId, newId));

    private bool IsUsed(LinkState? state) => (state is not null) && (Is(state.Dependency.PredecessorId, newId) || Is(state.Dependency.SuccessorId, newId));

    private TaskNumbers Map(TaskNumbers source)
    {
        if (!numbers.TryGetValue(source, out var result))
        {
            result = source.Renamed(id, newId);
            numbers[source] = result;
        }

        return result;
    }

    private static bool Is(string? x, string y) => String.Equals(x, y, StringComparison.Ordinal);

    [return: NotNullIfNotNull(nameof(value))]
    private string? Map(string? value) => Is(value, id) ? newId : value;

    private GanttTask Map(GanttTask task) =>
        Is(task.Id, id) || Is(task.ParentId, id) ? task with { Id = Map(task.Id), ParentId = Map(task.ParentId) } : task;

    private GanttDependency Map(GanttDependency dependency) =>
        Is(dependency.PredecessorId, id) || Is(dependency.SuccessorId, id)
            ? dependency with { PredecessorId = Map(dependency.PredecessorId), SuccessorId = Map(dependency.SuccessorId) }
            : dependency;

    private TaskState? Map(TaskState? state) => state is null ? null : state with { Task = Map(state.Task) };

    private LinkState? Map(LinkState? state) => state is null ? null : state with { Dependency = Map(state.Dependency) };
}

internal sealed class ResourceRenaming(string id, string newId) : IRenaming
{
    public GanttSnapshot? Map(GanttSnapshot snapshot)
    {
        if (snapshot.FindResource(id) is null)
        {
            return snapshot;
        }

        if (snapshot.FindResource(newId) is not null)
        {
            return null;
        }

        var draft = new SnapshotDraft(snapshot);
        draft.RenameResource(Map, Map);
        return draft.Build(snapshot.Version);
    }

    public HistoryStep? Map(HistoryStep step) =>
        Uses(step.Before) || Uses(step.After)
            ? null
            : step with
            {
                Before = step.Before with { Resources = Map(step.Before.Resources) },
                After = step.After with { Resources = Map(step.After.Resources) },
                Tasks = [.. step.Tasks.Select(x => x with { Before = Map(x.Before), After = Map(x.After) })],
                Resources = [.. step.Resources.Select(x => x with { Before = x.Before is null ? null : Map(x.Before), After = x.After is null ? null : Map(x.After) })]
            };

    private static bool Is(string? x, string y) => String.Equals(x, y, StringComparison.Ordinal);

    private bool Uses(HistorySide side) => side.Resources.Any(x => Is(x.Id, newId));

    [return: NotNullIfNotNull(nameof(value))]
    private string? Map(string? value) => Is(value, id) ? newId : value;

    private ImmutableArray<GanttResource> Map(ImmutableArray<GanttResource> resources) => [.. resources.Select(Map)];

    private GanttResource Map(GanttResource resource) =>
        Is(resource.Id, id) || Is(resource.ParentId, id) ? resource with { Id = Map(resource.Id), ParentId = Map(resource.ParentId) } : resource;

    private GanttTask Map(GanttTask task) =>
        task.Assignments.Any(x => Is(x.ResourceId, id))
            ? task with { Assignments = [.. task.Assignments.Select(x => x with { ResourceId = Map(x.ResourceId) })] }
            : task;

    private TaskState? Map(TaskState? state) => state is null ? null : state with { Task = Map(state.Task) };
}
