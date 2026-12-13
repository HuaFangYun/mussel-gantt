namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const int SelectionDelay = 50;

    private static readonly ConditionalWeakTable<Gantt, SemaphoreSlim> Gates = [];

    private static readonly AsyncLocal<GateTurn?> CurrentTurn = new();

    private readonly ScriptStamps stamps = new();

    private int rejections;

    private bool writing;

    private int selectionTicket;

    [Parameter]
    public GanttCommitMode CommitMode { get; set; }

    [Parameter]
    public Func<GanttTask, GanttTaskPermissions>? TaskPermissions { get; set; }

    [Parameter]
    public Func<GanttTaskCorrectionContext, GanttTask>? TaskCorrector { get; set; }

    [Parameter]
    public EventCallback<GanttSelection> SelectionChanged { get; set; }

    [Parameter]
    public EventCallback<GanttCommitRejectedEventArgs> CommitRejected { get; set; }

    public GanttSelection Selection { get; private set; } = GanttSelection.Empty;

    private SemaphoreSlim Gate => Gates.GetValue(Gantt, static _ => new SemaphoreSlim(1, 1));

    public ValueTask SelectAsync(IEnumerable<string> taskIds) => SelectAsync(taskIds, []);

    public async ValueTask SelectAsync(IEnumerable<string> taskIds, IEnumerable<GanttDependencyKey> dependencies)
    {
        var current = Gantt.Snapshot;
        string[] tasks = [.. taskIds.Where(layout.IsVisible).Distinct(StringComparer.Ordinal)];
        GanttDependencyKey[] keys = [.. dependencies.Where(x => Selectable(current, x)).Distinct()];
        var selection = new GanttSelection
        {
            TaskIds = tasks,
            Dependencies = keys,
            ActiveTaskId = tasks.Length > 0 ? tasks[0] : Selection.ActiveTaskId,
            ActiveColumnId = Selection.ActiveColumnId,
            WholeRows = tasks.Length > 0
        };
        await SetSelectionAsync(selection).ConfigureAwait(true);
        await PushSelectionAsync().ConfigureAwait(true);
    }

    public ValueTask ClearSelectionAsync() => SelectAsync([], []);

    internal GanttTaskPermissions PermissionsOf(GanttTask task) =>
        ReadOnly ? GanttTaskPermissions.None : TaskPermissions?.Invoke(task) ?? GanttTaskPermissions.All;

    internal bool Allows(string id, GanttTaskPermissions needed) =>
        (Gantt.Snapshot.Find(id) is { } task) && ((PermissionsOf(task) & needed) == needed);

    internal Task OnSelectionAsync(GanttSelection selection) => SetSelectionAsync(Normalize(selection));

    internal GanttSelection? SelectionOf(JsonElement? json)
    {
        if (json is not { ValueKind: JsonValueKind.Object } element)
        {
            return null;
        }

        var tasks = new List<string>();
        if (element.TryGetProperty("tasks", out var list) && (list.ValueKind == JsonValueKind.Array))
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.GetString() is { } id)
                {
                    tasks.Add(id);
                }
            }
        }

        if ((RangeOf(element) is { } range) && SameRows(element))
        {
            var current = Gantt.Snapshot;
            for (var row = Math.Min(range.From, range.To); row <= Math.Min(Math.Max(range.From, range.To), layout.Count - 1); row++)
            {
                if (layout[row] >= 0)
                {
                    tasks.Add(current.Tasks[layout[row]].Id);
                }
            }
        }

        if (element.TryGetProperty("excluded", out var skipped) && (skipped.ValueKind == JsonValueKind.Array) && (skipped.GetArrayLength() > 0))
        {
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in skipped.EnumerateArray())
            {
                if (item.GetString() is { } id)
                {
                    excluded.Add(id);
                }
            }

            tasks.RemoveAll(excluded.Contains);
        }

        var flat = new List<string>();
        if (element.TryGetProperty("links", out var pairs) && (pairs.ValueKind == JsonValueKind.Array))
        {
            foreach (var item in pairs.EnumerateArray())
            {
                flat.Add(item.GetString() ?? string.Empty);
            }
        }

        return new GanttSelection
        {
            TaskIds = [.. Ordered(tasks)],
            Dependencies = ScriptCalls.Keys([.. flat]),
            ActiveTaskId = element.TryGetProperty("active", out var active) && (active.ValueKind == JsonValueKind.String) ? active.GetString() : null,
            ActiveColumnId = element.TryGetProperty("column", out var column) && (column.ValueKind == JsonValueKind.String) ? column.GetString() : null,
            WholeRows = element.TryGetProperty("rows", out var rows) && (rows.ValueKind == JsonValueKind.True)
        };
    }

    internal bool StaleRange(JsonElement? json) =>
        (json is { ValueKind: JsonValueKind.Object } element) && (RangeOf(element) is not null) && !SameRows(element);

    internal async Task ReportAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }

            throw;
        }
    }

    internal async Task<T> ReportAsync<T>(Task<T> task)
    {
        try
        {
            return await task.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }

            throw;
        }
    }

    private static async Task<T> HandleAsync<T>(GateTurn? turn, Func<Task<T>> handler)
    {
        if (turn is null)
        {
            return await handler().ConfigureAwait(true);
        }

        turn.Handling = true;
        try
        {
            return await handler().ConfigureAwait(true);
        }
        finally
        {
            turn.Handling = false;
        }
    }

    private static async Task HandleAsync(GateTurn? turn, Func<Task> handler)
    {
        if (turn is null)
        {
            await handler().ConfigureAwait(true);
            return;
        }

        turn.Handling = true;
        try
        {
            await handler().ConfigureAwait(true);
        }
        finally
        {
            turn.Handling = false;
        }
    }

    private static GanttReason Reason(GanttReasonKind kind) => new(kind);

    private static GanttReason? Canceled(bool cancel, string? reason) =>
        !cancel ? null : String.IsNullOrEmpty(reason) ? Reason(GanttReasonKind.Canceled) : new GanttReason(GanttReasonKind.App, reason);

    private static (int From, int To)? RangeOf(JsonElement element) =>
        element.TryGetProperty("from", out var fromValue) && element.TryGetProperty("to", out var toValue) &&
        fromValue.TryGetInt32(out var from) && toValue.TryGetInt32(out var to) && (from >= 0) && (to >= 0)
            ? (from, to)
            : null;

    private bool SameRows(JsonElement element) =>
        !element.TryGetProperty("stamp", out var stamp) || !stamp.TryGetInt32(out var value) || (value == rowStamp);

    private async Task<GateTurn?> EnterGateAsync()
    {
        var gate = Gate;
        if ((CurrentTurn.Value is { Handling: true } turn) && ReferenceEquals(turn.Gate, gate))
        {
            return null;
        }

        await gate.WaitAsync().ConfigureAwait(true);
        return new GateTurn(gate);
    }

    private async Task<ScriptCommitResult> CommitAsync(
        GanttOperation operation,
        int rejectionsSeen,
        GanttSelection? selection,
        bool own,
        Func<CommitPlan> plan,
        Func<GanttChangedEventArgs, Task<GanttReason?>> before,
        Func<GanttChangedEventArgs, Task> after,
        Func<Task<GanttReason?>>? prepare = null)
    {
        if (selection is not null)
        {
            await SetSelectionAsync(Normalize(selection)).ConfigureAwait(true);
        }

        var turn = await EnterGateAsync().ConfigureAwait(true);
        turn?.Begin();
        try
        {
            if (IsDisposed)
            {
                throw new OperationCanceledException();
            }

            if (rejectionsSeen < rejections)
            {
                return new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections);
            }

            var refused = prepare is null ? null : await HandleAsync(turn, prepare).ConfigureAwait(true);
            var current = refused is not null ? new CommitPlan(refused, null, null) : plan();
            if (Previews(current))
            {
                if (await PreviewAsync(current, plan).ConfigureAwait(true) is not { } confirmed)
                {
                    rejections++;
                    return new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections);
                }

                current = confirmed;
            }

            if ((current.Rejection is null) && current.Preview!.HasChanges)
            {
                var start = Gantt.Snapshot;
                var planned = current.Preview;
                var reason = await HandleAsync(turn, () => before(planned.ToArgs(GanttChangeOrigin.User))).ConfigureAwait(true);
                current = reason is not null ? new CommitPlan(reason, null, null) : ReferenceEquals(start, Gantt.Snapshot) ? current : plan();
            }

            if (current.Rejection is { } rejected)
            {
                rejections++;
                var localized = Gantt.EffectiveOptions.Localize(rejected);
                await HandleAsync(turn, () => CommitRejected.InvokeAsync(new GanttCommitRejectedEventArgs(operation, localized))).ConfigureAwait(true);
                return new ScriptCommitResult(false, Gantt.Snapshot.Version, localized.Message, rejections);
            }

            var preview = current.Preview!;
            if (preview.HasChanges)
            {
                writing = own;
                try
                {
                    Gantt.Apply(preview, null, GanttChangeOrigin.User);
                }
                finally
                {
                    writing = false;
                }

                await HandleAsync(turn, () => after(preview.ToArgs(GanttChangeOrigin.User))).ConfigureAwait(true);
            }

            await RefreshCommandsAsync().ConfigureAwait(true);
            return new ScriptCommitResult(true, Gantt.Snapshot.Version, null, rejections, current.CreatedId, PushedNotice(preview.Pushed));
        }
        finally
        {
            turn?.End();
        }
    }

    private string? PushedNotice(int pushed)
    {
        if (pushed == 0)
        {
            return null;
        }

        var format = Gantt.EffectiveOptions.Text(CultureInfo.CurrentUICulture, static x => x.PushedTasksFormat);
        return MusselGanttOptions.Fill(format.Length > 0 ? format : "{0}", pushed.ToString(CultureInfo.InvariantCulture));
    }

    private CommitPlan Plan(GanttReason? reason, Action<SnapshotEditor> edit, string? createdId = null, DateOnly? date = null, GanttOperation? correction = null, string? dropValue = null)
    {
        if (reason is not null)
        {
            return new CommitPlan(reason, null, null);
        }

        try
        {
            var source = Gantt.Snapshot;
            var preview = Gantt.Preview(editor =>
            {
                edit(editor);
                Correct(editor, correction, source, dropValue);
            });
            return preview.Refusal is { } refusal ? new CommitPlan(refusal, null, null) : new CommitPlan(null, preview, createdId);
        }
        catch (GanttException ex)
        {
            return new CommitPlan(ex.Reason ?? (date is { } value ? new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [DateText(value)] } : Reason(GanttReasonKind.Changed)), null, null);
        }
    }

    private void Correct(SnapshotEditor editor, GanttOperation? operation, GanttSnapshot source, string? dropValue = null)
    {
        if ((operation is { } kind) && (TaskCorrector is { } corrector))
        {
            editor.Correct(source, (before, after) => corrector(new GanttTaskCorrectionContext(kind, before, after, source, dropValue)));
        }
    }

    private GanttSelection Normalize(GanttSelection selection)
    {
        var current = Gantt.Snapshot;
        return selection with
        {
            TaskIds = [.. selection.TaskIds.Where(layout.IsVisible).Distinct(StringComparer.Ordinal)],
            Dependencies = [.. selection.Dependencies.Where(x => Selectable(current, x)).Distinct()],
            ActiveTaskId = (selection.ActiveTaskId is { } active) && !layout.IsVisible(active) ? null : selection.ActiveTaskId
        };
    }

    private bool Selectable(GanttSnapshot current, GanttDependencyKey key) =>
        !ByResource && (current.FindDependency(key.PredecessorId, key.SuccessorId) is not null) && !layout.IsFiltered(key.PredecessorId) && !layout.IsFiltered(key.SuccessorId);

    private async Task SetSelectionAsync(GanttSelection selection)
    {
        if (Same(selection, Selection))
        {
            return;
        }

        var moved = showTaskPath && !String.Equals(selection.ActiveTaskId, Selection.ActiveTaskId, StringComparison.Ordinal);
        Selection = selection;
        if (moved)
        {
            StateHasChanged();
        }

        var ticket = ++selectionTicket;
        _ = NotifySelectionAsync(ticket);
        await RefreshCommandsAsync().ConfigureAwait(true);
    }

    private async Task NotifySelectionAsync(int ticket)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(SelectionDelay), TimeProvider ?? TimeProvider.System).ConfigureAwait(true);
            await InvokeAsync(async () =>
            {
                if (!IsDisposed && (ticket == selectionTicket))
                {
                    await SelectionChanged.InvokeAsync(Selection).ConfigureAwait(true);
                }
            }).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }
        }
    }

    private static bool Same(GanttSelection x, GanttSelection y) =>
        x.TaskIds.SequenceEqual(y.TaskIds, StringComparer.Ordinal) && x.Dependencies.SequenceEqual(y.Dependencies) &&
        String.Equals(x.ActiveTaskId, y.ActiveTaskId, StringComparison.Ordinal) && String.Equals(x.ActiveColumnId, y.ActiveColumnId, StringComparison.Ordinal) &&
        (x.WholeRows == y.WholeRows);

    private async Task PruneSelectionAsync()
    {
        var pruned = Normalize(Selection);
        if (Same(pruned, Selection))
        {
            return;
        }

        await SetSelectionAsync(pruned).ConfigureAwait(true);
        await PushSelectionAsync().ConfigureAwait(true);
    }

    private async Task RenameAsync(ImmutableArray<GanttIdChange> renamed)
    {
        var map = renamed.ToDictionary(static x => x.OldId, static x => x.NewId, StringComparer.Ordinal);
        string Map(string id) => map.GetValueOrDefault(id, id);
        var row = Selection.ActiveTaskId is { } previous ? layout.AnchorOf(previous) : -1;
        var collapsedChanged = collapsed.Any(map.ContainsKey);
        if (collapsedChanged)
        {
            collapsed = ImmutableHashSet.CreateRange(StringComparer.Ordinal, collapsed.Select(Map));
        }

        if (filtered is not null)
        {
            filtered = new HashSet<string>(filtered.Select(Map), StringComparer.Ordinal);
        }

        if (rowAnchor is not null)
        {
            rowAnchor = Map(rowAnchor);
        }

        var selection = Selection with
        {
            TaskIds = [.. Selection.TaskIds.Select(Map)],
            Dependencies = [.. Selection.Dependencies.Select(x => new GanttDependencyKey(Map(x.PredecessorId), Map(x.SuccessorId)))],
            ActiveTaskId = Selection.ActiveTaskId is { } active ? Map(active) : null
        };
        await SetSelectionAsync(selection).ConfigureAwait(true);
        await PushSelectionAsync(row).ConfigureAwait(true);
        if (collapsedChanged)
        {
            await NotifyAsync(CollapsedIdsChanged, collapsed).ConfigureAwait(true);
        }
    }

    private Task PushSelectionAsync(int row = -1) =>
        RunScriptAsync("select", Selection.TaskIds, ScriptCalls.Flatten(Selection.Dependencies), Selection.ActiveTaskId, Selection.ActiveColumnId, Selection.WholeRows, row);

    private async Task RunScriptAsync(string method, params object?[] arguments)
    {
        if (controller is not { } current)
        {
            return;
        }

        try
        {
            await current.InvokeVoidAsync(method, arguments).ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private void RecordChange(GanttChangedEventArgs e)
    {
        if (!writing || (e.Origin != GanttChangeOrigin.User))
        {
            stamps.Record(e);
        }
    }

    private sealed record CommitPlan(GanttReason? Rejection, GanttPreview? Preview, string? CreatedId);

    private sealed class GateTurn(SemaphoreSlim gate)
    {
        public SemaphoreSlim Gate => gate;

        public bool Handling { get; set; }

        public void Begin() => CurrentTurn.Value = this;

        public void End()
        {
            Handling = false;
            CurrentTurn.Value = null;
            gate.Release();
        }
    }
}
