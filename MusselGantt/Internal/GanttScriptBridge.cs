namespace MusselGantt.Internal;

using System.Text.Json;

using Microsoft.JSInterop;

internal sealed class GanttScriptBridge(MusselGanttView view)
{
    [JSInvokable]
    public void SetWindow(int originDay, int firstRow, int lastRow, int firstDay, int lastDay)
    {
        if (!view.IsDisposed)
        {
            view.OnWindow(originDay, firstRow, lastRow, firstDay, lastDay);
        }
    }

    [JSInvokable]
    public void SetTextSize(double size)
    {
        if (!view.IsDisposed)
        {
            view.OnTextSize(size);
        }
    }

    [JSInvokable]
    public void SetBarHeight(double height)
    {
        if (!view.IsDisposed)
        {
            view.OnBarHeight(height);
        }
    }

    [JSInvokable]
    public Task<double> ZoomAsync(int originDay, double dayWidth, int firstDay, int lastDay) =>
        view.IsDisposed ? Task.FromResult(dayWidth) : view.OnZoomAsync(originDay, dayWidth, firstDay, lastDay);

    [JSInvokable]
    public Task SetTableWidthAsync(double width) => view.IsDisposed ? Task.CompletedTask : view.OnTableWidthAsync(width);

    [JSInvokable]
    public Task SetColumnWidthAsync(string id, double width) => view.IsDisposed ? Task.CompletedTask : view.OnColumnWidthAsync(id, width);

    [JSInvokable]
    public Task ToggleAsync(string id) => view.IsDisposed ? Task.CompletedTask : view.OnToggleAsync(id);

    [JSInvokable]
    public Task ToggleResourceAsync(string id) => view.IsDisposed ? Task.CompletedTask : view.OnToggleResourceAsync(id);

    [JSInvokable]
    public Task ScrolledAsync(int originDay, double leftDay, double top) =>
        view.IsDisposed ? Task.CompletedTask : view.OnScrolledAsync(originDay, leftDay, top);

    [JSInvokable]
    public Task SelectAsync(JsonElement selection) =>
        view.IsDisposed ? Task.CompletedTask : view.ReportAsync(view.OnSelectionAsync(view.SelectionOf(selection) ?? GanttSelection.Empty));

    [JSInvokable]
    public async Task<JsonElement> CommitTaskAsync(string operation, string id, long value, bool calendarDays, long startVersion, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitTaskAsync(OperationOf(operation), id, value, calendarDays, startVersion, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> CommitReassignAsync(string id, long value, bool calendarDays, long startVersion, int fromRow, int toRow, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitTaskAsync(GanttOperation.Move, id, value, calendarDays, startVersion, rejectionsSeen, view.SelectionOf(selection), fromRow, toRow, rowStamp)).ConfigureAwait(true));

    [JSInvokable]
    public JsonElement DropRows(string id, int row, int rowStamp) => ScriptJson.ToElement(view.IsDisposed ? MusselGanttView.NoDrops : view.DropRows(id, row, rowStamp));

    [JSInvokable]
    public async Task<JsonElement> CommitAddTaskAsync(long start, long finish, bool calendarDays, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitAddTaskAsync(start, finish, calendarDays, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public JsonElement ExternalRows(int rowStamp) => ScriptJson.ToElement(view.IsDisposed ? MusselGanttView.NoExternal : view.ExternalRows(rowStamp));

    [JSInvokable]
    public async Task<JsonElement> CommitDropAsync(string? value, string? name, string? color, double? duration, int? unit, long start, bool calendarDays, int row, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitDropAsync(new ScriptDropItem(value, name, color, duration, unit is >= 0 and <= 2 ? (GanttDurationUnit)unit : null), start, calendarDays, row, rowStamp, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> CommitConnectAsync(string predecessorId, string successorId, int type, long startVersion, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitConnectAsync(predecessorId, successorId, (GanttDependencyType)type, startVersion, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> CommitReconnectAsync(string predecessorId, string successorId, bool movesPredecessor, string taskId, int type, long startVersion, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitReconnectAsync(new GanttDependencyKey(predecessorId, successorId), movesPredecessor, taskId, (GanttDependencyType)type, startVersion, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> CommitDependencyAsync(string predecessorId, string successorId, int type, string lag, int rejectionsSeen) =>
        ScriptJson.ToElement(await Run(() => view.CommitDependencyAsync(new GanttDependencyKey(predecessorId, successorId), (GanttDependencyType)type, lag, rejectionsSeen, null)).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> CommitCellAsync(string? taskId, string columnId, string text, long startVersion, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitCellAsync(taskId, columnId, text, startVersion, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> PasteCellsAsync(int row, string columnId, string[][] values, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.PasteCellsAsync(row, columnId, values, rowStamp, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> FillCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, string? text, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.FillCellsAsync(fromRow, toRow, fromColumn, toColumn, text, rowStamp, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> FillAsync(int fromRow, int toRow, string fromColumn, string toColumn, int targetRow, bool toggled, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.FillAsync(fromRow, toRow, fromColumn, toColumn, targetRow, toggled, rowStamp, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public async Task<JsonElement> ClearCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, int rowStamp, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.ClearCellsAsync(fromRow, toRow, fromColumn, toColumn, rowStamp, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public Task<string?> CopyCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, int rowStamp) =>
        Run(() => view.CopyCellsFromScriptAsync(fromRow, toRow, fromColumn, toColumn, rowStamp));

    [JSInvokable]
    public JsonElement Unconnectable(string fixedId, bool fixedIsPredecessor, string? predecessorId, string? successorId) =>
        ScriptJson.ToElement(view.IsDisposed
            ? new ScriptTargets(new Dictionary<string, string>(), new Dictionary<string, string>())
            : view.UnconnectableTargets(fixedId, fixedIsPredecessor, (predecessorId is not null) && (successorId is not null) ? new GanttDependencyKey(predecessorId, successorId) : null));

    [JSInvokable]
    public JsonElement MoveTargets(string id, JsonElement selection) =>
        ScriptJson.ToElement(view.IsDisposed ? new ScriptMove(0, null, []) : view.MoveTargets(id, view.SelectionOf(selection)));

    [JSInvokable]
    public JsonElement ReorderTargets(JsonElement selection) =>
        ScriptJson.ToElement(view.IsDisposed ? new ScriptReorder(0, null, []) : view.ReorderTargets(view.SelectionOf(selection)));

    [JSInvokable]
    public async Task<JsonElement> CommitReorderAsync(string? aboveId, long startVersion, int rejectionsSeen, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.CommitReorderAsync(aboveId, startVersion, rejectionsSeen, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public void AnswerPreview(bool confirmed)
    {
        if (!view.IsDisposed)
        {
            view.AnswerPreview(confirmed);
        }
    }

    [JSInvokable]
    public Task ExecuteCommandAsync(string name, string? argument, JsonElement? selection) =>
        view.IsDisposed ? Task.CompletedTask : view.ReportAsync(view.StaleRange(selection) ? view.CommandRowsChangedAsync() : view.ExecuteFromScriptAsync(name, view.SelectionOf(selection), argument));

    [JSInvokable]
    public async Task<JsonElement> MenuAsync(string kind, string? columnId, JsonElement? selection) =>
        ScriptJson.ToElement(await Run(() => view.MenuAsync(kind, columnId, view.SelectionOf(selection))).ConfigureAwait(true));

    [JSInvokable]
    public Task MenuItemAsync(string name, string? argument, JsonElement? selection) =>
        view.IsDisposed ? Task.CompletedTask : view.ReportAsync(view.StaleRange(selection) ? view.CommandRowsChangedAsync() : view.OnMenuItemAsync(name, argument, view.SelectionOf(selection)));

    [JSInvokable]
    public Task PointerAsync(bool doubleClick, int kind, string? taskId, string? predecessorId, string? successorId, long? day, bool shift, bool ctrl, bool alt, bool meta) =>
        view.IsDisposed
            ? Task.CompletedTask
            : view.ReportAsync(view.OnElementPointerAsync(doubleClick, (GanttElementKind)kind, taskId, (predecessorId is not null) && (successorId is not null) ? new GanttDependencyKey(predecessorId, successorId) : null, day, shift, ctrl, alt, meta));

    private static GanttOperation OperationOf(string operation) => operation switch
    {
        "start" => GanttOperation.Start,
        "finish" => GanttOperation.Finish,
        "progress" => GanttOperation.Progress,
        _ => GanttOperation.Move
    };

    private Task<T> Run<T>(Func<Task<T>> action) => view.IsDisposed ? Task.FromException<T>(new ObjectDisposedException(nameof(MusselGanttView))) : view.ReportAsync(action());
}
