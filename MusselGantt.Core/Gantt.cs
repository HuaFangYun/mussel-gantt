namespace MusselGantt;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;

using MusselGantt.Internal;

public sealed class Gantt
{
    private readonly GanttHistory history = new();

    private GanttSnapshot built;

    private SnapshotDraft? draft;

    private GanttSnapshot saved;

    private int updateDepth;

    private GanttSnapshot? updateBefore;

    private ChangeSet? updateChanges;

    private GanttWriteOptions? updateOptions;

    private GanttChangeOrigin updateOrigin;

    private MusselGanttOptions? registeredOptions;

    private BindingHub? binding;

    public Gantt()
        : this(GanttSnapshot.Empty)
    {
    }

    internal Gantt(GanttSnapshot snapshot)
    {
        built = snapshot;
        saved = snapshot;
    }

    public event EventHandler<GanttChangedEventArgs>? Changed;

    public GanttSnapshot Snapshot
    {
        get
        {
            if (draft is not null)
            {
                built = draft.Build(updateBefore!.Version + 1);
                draft = null;
            }

            return built;
        }
        private set
        {
            built = value;
            draft = null;
        }
    }

    public JsonTypeInfo? DataType { get; init; }

    public MusselGanttOptions? Options { get; init; }

    public bool CanUndo => (updateDepth == 0) && history.CanUndo;

    public bool CanRedo => (updateDepth == 0) && history.CanRedo;

    public int UndoLimit
    {
        get => history.Limit;
        set => history.Limit = value;
    }

    public bool IsModified => !SnapshotContent.Same(Snapshot, saved);

    internal MusselGanttOptions EffectiveOptions => Options ?? registeredOptions ?? MusselGanttOptions.Default;

    public GanttTask? Find(string id) => draft is null ? built.Find(id) : draft.Find(id);

    public GanttBinding<T> Bind<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T source, Action<GanttBindingLists<T>> lists)
        where T : class
    {
        if (binding is not null)
        {
            throw new InvalidOperationException("The Gantt chart is already bound.");
        }

        if (updateDepth > 0)
        {
            throw new InvalidOperationException("The Gantt chart cannot be bound inside BeginUpdate.");
        }

        var result = new GanttBinding<T>(this, source);
        binding = result.Hub;
        try
        {
            lists(new GanttBindingLists<T>(result.Hub, source));
            result.Hub.Reload();
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public void Add(GanttTask task, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddTask(task, beforeId));

    public void Replace(GanttTask task, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceTask(task));

    public void Delete(IEnumerable<string> taskIds, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.DeleteTasks(taskIds));

    public void Move(string taskId, string? parentId, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveTask(taskId, parentId, beforeId));

    public void Indent(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Indent(taskId));

    public void Outdent(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Outdent(taskId));

    public void MoveUp(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveUp(taskId));

    public void MoveDown(string taskId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.MoveDown(taskId));

    public void SetStart(string taskId, DateTime start, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetStart(taskId, start));

    public void SetFinish(string taskId, DateTime finish, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetFinish(taskId, finish));

    public void SetDuration(string taskId, double duration, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetDuration(taskId, duration));

    public void SetWorkingTime(string taskId, TimeSpan workingTime, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetWorkingTime(taskId, workingTime));

    public void SetDates(string taskId, DateTime start, DateTime finish, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetDates(taskId, start, finish));

    public void Shift(string taskId, double workingDays, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Shift(taskId, workingDays));

    public void Shift(string taskId, TimeSpan workingTime, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.Shift(taskId, workingTime));

    public void SetProgress(string taskId, int progress, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetProgress(taskId, progress));

    public void Connect(GanttDependency dependency, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddDependency(dependency));

    public void Disconnect(string predecessorId, string successorId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.RemoveDependency(new GanttDependencyKey(predecessorId, successorId)));

    public void Replace(GanttDependency dependency, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceDependency(dependency));

    public void SetPredecessors(string taskId, IEnumerable<GanttDependency> dependencies, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetPredecessors(taskId, dependencies));

    public void Add(GanttResource resource, string? beforeId = null, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.AddResource(resource, beforeId));

    public void Replace(GanttResource resource, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.ReplaceResource(resource));

    public void DeleteResources(IEnumerable<string> resourceIds, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.DeleteResources(resourceIds));

    public void RenameTask(string id, string newId)
    {
        RequireOutsideUpdate();
        if (!Snapshot.Contains(id))
        {
            throw new GanttException($"The task '{id}' does not exist.");
        }

        if (String.IsNullOrEmpty(newId))
        {
            throw new GanttException("The ID of a task is empty.");
        }

        if (String.Equals(id, newId, StringComparison.Ordinal))
        {
            return;
        }

        if (Snapshot.Contains(newId))
        {
            throw new GanttException($"The task '{newId}' already exists.");
        }

        if (binding?.CheckTaskId(newId) is { } refusal)
        {
            throw new GanttException(refusal.Message);
        }

        Rename(new TaskRenaming(id, newId), [new GanttIdChange(id, newId)], []);
    }

    public void RenameResource(string id, string newId)
    {
        RequireOutsideUpdate();
        if (Snapshot.FindResource(id) is null)
        {
            throw new GanttException($"The resource '{id}' does not exist.");
        }

        if (String.IsNullOrEmpty(newId))
        {
            throw new GanttException("The ID of a resource is empty.");
        }

        if (String.Equals(id, newId, StringComparison.Ordinal))
        {
            return;
        }

        if (Snapshot.FindResource(newId) is not null)
        {
            throw new GanttException($"The resource '{newId}' already exists.");
        }

        if (binding?.CheckResourceId(newId) is { } refusal)
        {
            throw new GanttException(refusal.Message);
        }

        Rename(new ResourceRenaming(id, newId), [], [new GanttIdChange(id, newId)]);
    }

    public void SetCalendar(GanttCalendar calendar, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetCalendar(calendar));

    public void SetCalendars(IEnumerable<GanttCalendar> calendars, string projectCalendarId, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetCalendars(calendars, projectCalendarId));

    public void SetStatusDate(DateTime? statusDate, GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, editor => editor.SetStatusDate(statusDate));

    public void Reschedule(GanttWriteOptions? options = null) =>
        Write(options, GanttChangeOrigin.Api, static editor => editor.Reschedule());

    public IDisposable BeginUpdate(GanttWriteOptions? options = null) => BeginUpdate(options, GanttChangeOrigin.Api);

    public void Undo() => UndoStep();

    public void Redo() => RedoStep();

    public void ClearHistory() => history.Clear();

    public void MarkSaved() => saved = Snapshot;

    public void Save(Stream stream) => GanttJsonFormat.Write(stream, Snapshot, DataType);

    public Task SaveAsync(Stream stream, CancellationToken cancellationToken = default) =>
        GanttJsonFormat.WriteAsync(stream, Snapshot, DataType, cancellationToken);

    public string ToJson() => GanttJsonFormat.ToJson(Snapshot, DataType);

    public string ToJson(GanttSnapshot snapshot) => GanttJsonFormat.ToJson(snapshot, DataType);

    public ImmutableArray<GanttIssue> Load(Stream stream, GanttWriteOptions? options = null) => Reset(GanttJsonFormat.Parse(stream), options);

    public async Task<ImmutableArray<GanttIssue>> LoadAsync(Stream stream, GanttWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Reset(await GanttJsonFormat.ParseAsync(stream, cancellationToken).ConfigureAwait(true), options);

    public ImmutableArray<GanttIssue> LoadJson(string json, GanttWriteOptions? options = null) => Reset(GanttJsonFormat.Parse(json), options);

    internal void UseRegisteredOptions(MusselGanttOptions? registered) => registeredOptions ??= registered;

    internal bool IsUpdating => updateDepth > 0;

    internal bool CanChangeTasks => binding?.CanChangeTasks ?? true;

    internal bool CanChangeDependencies => binding?.CanChangeDependencies ?? true;

    internal string NewTaskId() => binding?.NewTaskId() ?? GanttIds.Create();

    internal string NewResourceId() => binding?.NewResourceId() ?? GanttIds.Create();

    internal void Unbind(BindingHub hub)
    {
        if (ReferenceEquals(binding, hub))
        {
            binding = null;
        }
    }

    internal void Reload(GanttSnapshot snapshot)
    {
        var before = Snapshot;
        Snapshot = snapshot;
        history.Clear();
        MarkSaved();
        var args = new GanttChangedEventArgs(before, Snapshot, GanttChangeOrigin.Load, null, new ChangeSet()) { IsReset = true };
        binding?.Write(args);
        Changed?.Invoke(this, args);
    }

    internal IReadOnlyCollection<string>? UndoStep() => CanUndo ? Restore(history.Undo(Snapshot, DataType), GanttChangeOrigin.Undo) : null;

    internal IReadOnlyCollection<string>? RedoStep() => CanRedo ? Restore(history.Redo(Snapshot, DataType), GanttChangeOrigin.Redo) : null;

    internal void Write(GanttWriteOptions? options, GanttChangeOrigin origin, Action<SnapshotEditor> edit)
    {
        if (updateDepth > 0)
        {
            WriteUpdate(edit);
            return;
        }

        var before = Snapshot;
        var editor = new SnapshotEditor(before, DataType);
        edit(editor);
        editor.Complete();
        if (!editor.Changes.HasChanges)
        {
            return;
        }

        var after = editor.Build(before.Version + 1);
        if (!ChangeSet.Between(before, after, editor.Changes).HasChanges)
        {
            binding?.Write(editor.Changes.ToArgs(before, before, origin, options?.Tag));
            return;
        }

        if (binding?.Check(before, after, editor.Changes) is { } refusal)
        {
            throw new GanttException(refusal.Message);
        }

        Commit(before, after, editor.Changes, origin, options);
    }

    internal GanttPreview Preview(Action<SnapshotEditor> edit)
    {
        var before = Snapshot;
        var editor = new SnapshotEditor(before, DataType);
        edit(editor);
        editor.Complete();
        if (!editor.Changes.HasChanges)
        {
            return new GanttPreview(before, before, editor.Changes, editor.PushedCount);
        }

        var after = editor.Build(before.Version + 1);
        var net = ChangeSet.Between(before, after, editor.Changes);
        if (!net.HasChanges)
        {
            return new GanttPreview(before, before, net, 0);
        }

        return new GanttPreview(before, after, editor.Changes, editor.PushedCount) { Refusal = binding?.Check(before, after, editor.Changes)?.Reason };
    }

    internal bool Apply(GanttPreview preview, GanttWriteOptions? options, GanttChangeOrigin origin)
    {
        if (!ReferenceEquals(Snapshot, preview.Before))
        {
            return false;
        }

        if (!preview.Changes.HasChanges)
        {
            return true;
        }

        if (binding?.Check(preview.Before, preview.After, preview.Changes) is { } refusal)
        {
            throw new GanttException(refusal.Message);
        }

        if (updateDepth > 0)
        {
            Snapshot = preview.After.WithVersion(updateBefore!.Version + 1);
            updateChanges!.Merge(preview.Changes);
            return true;
        }

        Commit(preview.Before, preview.After, preview.Changes, origin, options);
        return true;
    }

    internal IDisposable BeginUpdate(GanttWriteOptions? options, GanttChangeOrigin origin)
    {
        if (updateDepth == 0)
        {
            updateBefore = Snapshot;
            updateChanges = new ChangeSet();
            updateOptions = options;
            updateOrigin = origin;
        }

        updateDepth++;
        return new UpdateScope(this);
    }

    private void EndUpdate()
    {
        updateDepth--;
        if (updateDepth > 0)
        {
            return;
        }

        CommitUpdate();
        binding?.Sync();
    }

    private void WriteUpdate(Action<SnapshotEditor> edit)
    {
        var before = draft ?? new SnapshotDraft(built);
        var after = before.Branch();
        var editor = new SnapshotEditor(after, DataType);
        edit(editor);
        editor.Complete();
        if (!editor.Changes.HasChanges)
        {
            return;
        }

        if (binding?.Check(before, after, editor.Changes) is { } refusal)
        {
            throw new GanttException(refusal.Message);
        }

        before.Accept(after);
        draft = before;
        updateChanges!.Merge(editor.Changes);
    }

    private void CommitUpdate()
    {
        var before = updateBefore!;
        var after = Snapshot;
        var changes = updateChanges!;
        var options = updateOptions;
        updateBefore = null;
        updateChanges = null;
        updateOptions = null;
        if (!changes.HasChanges)
        {
            return;
        }

        var net = ChangeSet.Between(before, after, changes);
        if (!net.HasChanges)
        {
            Snapshot = before;
            return;
        }

        Commit(before, after, net, updateOrigin, options);
    }

    private void Commit(GanttSnapshot before, GanttSnapshot after, ChangeSet changes, GanttChangeOrigin origin, GanttWriteOptions? options)
    {
        Snapshot = after;
        history.Add(before, after, changes, options?.History ?? GanttHistoryMode.Record, DataType);
        var args = changes.ToArgs(before, after, origin, options?.Tag);
        binding?.Write(args);
        Changed?.Invoke(this, args);
    }

    private void RequireOutsideUpdate()
    {
        if (updateDepth > 0)
        {
            throw new InvalidOperationException("An ID cannot be renamed inside BeginUpdate.");
        }
    }

    private void Rename(IRenaming renaming, ImmutableArray<GanttIdChange> tasks, ImmutableArray<GanttIdChange> resources)
    {
        var before = Snapshot;
        var after = renaming.Map(before)!.WithVersion(before.Version + 1);
        Snapshot = after;
        history.Rename(renaming);
        saved = ReferenceEquals(saved, before) ? after : renaming.Map(saved) ?? saved;
        var args = new GanttChangedEventArgs(before, after, GanttChangeOrigin.Api, null, new ChangeSet()) { RenamedTasks = tasks, RenamedResources = resources };
        binding?.Write(args);
        Changed?.Invoke(this, args);
    }

    private HashSet<string>? Restore(GanttPreview? restored, GanttChangeOrigin origin)
    {
        if (restored is null)
        {
            return null;
        }

        Snapshot = restored.After;
        var args = restored.ToArgs(origin);
        binding?.Write(args);
        Changed?.Invoke(this, args);
        return restored.Changes.Targets;
    }

    private ImmutableArray<GanttIssue> Reset(GanttJsonDocument document, GanttWriteOptions? options)
    {
        if (binding is not null)
        {
            throw new InvalidOperationException("A bound Gantt chart cannot load JSON. Dispose the binding first.");
        }

        var (snapshot, issues) = GanttJsonFormat.Read(document, DataType, Snapshot.Version + 1);
        var before = Snapshot;
        Snapshot = snapshot;
        history.Clear();
        MarkSaved();
        if (updateDepth > 0)
        {
            updateBefore = Snapshot;
            updateChanges = new ChangeSet();
        }

        var localizer = EffectiveOptions;
        Changed?.Invoke(this, new GanttChangedEventArgs(before, Snapshot, GanttChangeOrigin.Load, options?.Tag, new ChangeSet()) { IsReset = true });
        return [.. issues.Select(localizer.Localize)];
    }

    private sealed class UpdateScope(Gantt gantt) : IDisposable
    {
        private Gantt? owner = gantt;

        public void Dispose()
        {
            var current = owner;
            owner = null;
            current?.EndUpdate();
        }
    }
}
