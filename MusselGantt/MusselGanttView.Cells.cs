namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    [Parameter]
    public GanttValidationMode ValidationMode { get; set; }

    [Parameter]
    public EventCallback<GanttCellCommittingEventArgs> CellCommitting { get; set; }

    [Parameter]
    public EventCallback<GanttCellCommittedEventArgs> CellCommitted { get; set; }

    internal Task<ScriptCommitResult> CommitCellAsync(string? taskId, string columnId, string text, long startVersion, int rejectionsSeen, GanttSelection? selection)
    {
        var column = ShownColumn(columnId);
        if (column is null)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        return CommitCellsAsync([new CellWrite(taskId, 0, column, text)], startVersion, true, true, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> PasteCellsAsync(int row, string columnId, string[][] values, int stamp, int rejectionsSeen, GanttSelection? selection)
    {
        if (stamp != rowStamp)
        {
            return RowsChangedAsync(GanttOperation.Cell, rejectionsSeen);
        }

        var writes = new List<CellWrite>();
        var shown = viewColumns.Shown;
        var first = ColumnIndex(columnId);
        if (first < 0)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        var newRow = 0;
        for (var i = 0; i < values.Length; i++)
        {
            var target = row + i;
            var taskId = (target < layout.Count) && (layout[target] >= 0) ? snapshot.Tasks[layout[target]].Id : null;
            if ((taskId is null) && (ByResource || ((target < layout.Count) && (layout[target] == RowLayout.TotalRow))))
            {
                continue;
            }

            var index = taskId is null ? newRow++ : 0;
            for (var j = 0; (j < values[i].Length) && (first + j < shown.Count); j++)
            {
                writes.Add(new CellWrite(taskId, index, shown[first + j], values[i][j]));
            }
        }

        return CommitCellsAsync(writes, null, false, true, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> FillCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, string? text, int stamp, int rejectionsSeen, GanttSelection? selection)
    {
        if (stamp != rowStamp)
        {
            return RowsChangedAsync(GanttOperation.Cell, rejectionsSeen);
        }

        var writes = new List<CellWrite>();
        var rows = TaskRows(fromRow, toRow);
        var range = ColumnRange(fromColumn, toColumn);
        if (rows.Count == 0)
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        foreach (var column in range)
        {
            var source = text ?? CellEditText(rows[0], column);
            foreach (var (id, _) in text is null ? rows.Skip(1) : rows)
            {
                writes.Add(new CellWrite(id, 0, column, source));
            }
        }

        return CommitCellsAsync(writes, null, false, true, rejectionsSeen, selection);
    }

    internal Task<ScriptCommitResult> ClearCellsAsync(int fromRow, int toRow, string fromColumn, string toColumn, int stamp, int rejectionsSeen, GanttSelection? selection)
    {
        if (stamp != rowStamp)
        {
            return RowsChangedAsync(GanttOperation.Cell, rejectionsSeen);
        }

        var writes = new List<CellWrite>();
        foreach (var column in ColumnRange(fromColumn, toColumn).Where(static x => x.Kind is GanttColumnKind.Name or GanttColumnKind.Predecessors or GanttColumnKind.Resources or GanttColumnKind.Notes or GanttColumnKind.Deadline or GanttColumnKind.Constraint or GanttColumnKind.Calendar))
        {
            foreach (var (id, _) in TaskRows(fromRow, toRow))
            {
                writes.Add(new CellWrite(id, 0, column, string.Empty));
            }
        }

        return CommitCellsAsync(writes, null, false, false, rejectionsSeen, selection);
    }

    internal async Task<string?> CopyCellsFromScriptAsync(int fromRow, int toRow, string fromColumn, string toColumn, int stamp)
    {
        if (stamp != rowStamp)
        {
            await RejectAsync(GanttOperation.Cell, Reason(GanttReasonKind.Changed)).ConfigureAwait(true);
            return null;
        }

        return CopyCells(fromRow, toRow, fromColumn, toColumn);
    }

    internal string CopyCells(int fromRow, int toRow, string fromColumn, string toColumn)
    {
        var range = ColumnRange(fromColumn, toColumn);
        var builder = new StringBuilder();
        for (var row = Math.Min(fromRow, toRow); row <= Math.Max(fromRow, toRow); row++)
        {
            var task = (row >= 0) && (row < layout.Count) && (layout[row] >= 0) ? snapshot.Tasks[layout[row]] : null;
            for (var i = 0; i < range.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append('\t');
                }

                builder.Append(Quote(task is null ? string.Empty : CellEditText((task.Id, layout[row]), range[i])));
            }

            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    private static string Quote(string text) =>
        (text.AsSpan().IndexOfAny('\t', '\r', '\n') >= 0) || ((text.Length > 0) && (text[0] == '"')) ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;

    private static int Rank(GanttColumnKind kind) => kind switch
    {
        GanttColumnKind.Start => 1,
        GanttColumnKind.Finish => 2,
        GanttColumnKind.Duration => 3,
        GanttColumnKind.Constraint => 4,
        GanttColumnKind.ConstraintDate => 5,
        _ => 0
    };

    private static bool CanWrite(bool group, GanttColumnKind kind, GanttTaskPermissions permissions) => kind switch
    {
        GanttColumnKind.Name or GanttColumnKind.Resources or GanttColumnKind.Mode or GanttColumnKind.Notes or GanttColumnKind.Deadline => (permissions & GanttTaskPermissions.Other) != 0,
        GanttColumnKind.Duration or GanttColumnKind.Start or GanttColumnKind.Finish => !group && ((permissions & GanttTaskPermissions.Dates) != 0),
        GanttColumnKind.Progress => !group && ((permissions & GanttTaskPermissions.Progress) != 0),
        GanttColumnKind.Predecessors => (permissions & GanttTaskPermissions.Dependencies) != 0,
        GanttColumnKind.Constraint or GanttColumnKind.ConstraintDate => !group && ((permissions & GanttTaskPermissions.Constraints) != 0),
        GanttColumnKind.Calendar or GanttColumnKind.IgnoreResourceCalendars => !group && ((permissions & GanttTaskPermissions.Dates) != 0),
        _ => false
    };

    private GanttColumn? ShownColumn(string id) => viewColumns.Shown.FirstOrDefault(x => String.Equals(x.Id, id, StringComparison.Ordinal));

    private int ColumnIndex(string id)
    {
        var shown = viewColumns.Shown;
        for (var i = 0; i < shown.Count; i++)
        {
            if (String.Equals(shown[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private List<GanttColumn> ColumnRange(string fromColumn, string toColumn)
    {
        var from = ColumnIndex(fromColumn);
        var to = ColumnIndex(toColumn);
        if ((from < 0) || (to < 0))
        {
            return [];
        }

        return [.. viewColumns.Shown.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1)];
    }

    private List<(string Id, int Row)> TaskRows(int fromRow, int toRow)
    {
        var list = new List<(string Id, int Row)>();
        for (var row = Math.Max(0, Math.Min(fromRow, toRow)); row <= Math.Min(layout.Count - 1, Math.Max(fromRow, toRow)); row++)
        {
            if (layout[row] >= 0)
            {
                list.Add((snapshot.Tasks[layout[row]].Id, layout[row]));
            }
        }

        return list;
    }

    private string CellEditText((string Id, int Row) target, GanttColumn column)
    {
        var task = snapshot.Tasks[target.Row];
        return WritableText(snapshot, task, column.Kind) ?? column.Kind switch
        {
            GanttColumnKind.Number => TextFormats.Number(snapshot, task.Id, Numbering),
            GanttColumnKind.Slack => Critical.StateOf(snapshot.Index.Rows.SlotAt(target.Row)).Slack is { } days ? DurationText(days) : string.Empty,
            GanttColumnKind.BaselineStart => ComparisonOf()?.GetBaseline(task.Id) is { } baseline ? EditDateTime(baseline.Start, baseline.Kind == GanttTaskKind.Milestone) : string.Empty,
            GanttColumnKind.BaselineFinish => ComparisonOf()?.GetBaseline(task.Id) is { } baseline ? EditDateTime(baseline.Finish, true) : string.Empty,
            GanttColumnKind.StartVariance => ComparisonOf()?.GetVariance(task.Id) is { } variance ? TextFormats.Variance(variance.Start, language) : string.Empty,
            GanttColumnKind.FinishVariance => ComparisonOf()?.GetVariance(task.Id) is { } variance ? TextFormats.Variance(variance.Finish, language) : string.Empty,
            _ => string.Empty
        };
    }

    private Task<ScriptCommitResult> CommitCellsAsync(IReadOnlyList<CellWrite> writes, long? startVersion, bool strict, bool correct, int rejectionsSeen, GanttSelection? selection) =>
        writes.Count == 0
            ? Task.FromResult(new ScriptCommitResult(true, Gantt.Snapshot.Version, null, rejections))
            : CommitCellsAsync(GanttOperation.Cell, () => writes, startVersion, strict, correct, rejectionsSeen, selection);

    private Task<ScriptCommitResult> RowsChangedAsync(GanttOperation operation, int rejectionsSeen) =>
        CommitCellsAsync(operation, static () => null, null, false, false, rejectionsSeen, null);

    private async Task<ScriptCommitResult> CommitCellsAsync(
        GanttOperation operation,
        Func<IReadOnlyList<CellWrite>?> writes,
        long? startVersion,
        bool strict,
        bool correct,
        int rejectionsSeen,
        GanttSelection? selection,
        Func<Task<GanttReason?>>? prepare = null)
    {
        List<GanttCellInput> applied = [];
        var unread = 0;
        string? created = null;
        var result = await CommitAsync(
            operation,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                applied = [];
                unread = 0;
                created = null;
                return writes() is { } list
                    ? PlanCells(list, startVersion, strict, correct ? operation : null, applied, out unread, out created)
                    : new CommitPlan(Reason(GanttReasonKind.Changed), null, null);
            },
            async changes =>
            {
                var args = new GanttCellCommittingEventArgs(operation, applied, changes);
                await CellCommitting.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => CellCommitted.InvokeAsync(new GanttCellCommittedEventArgs(operation, applied, changes)),
            prepare).ConfigureAwait(true);
        if (result.Accepted && (unread > 0))
        {
            var format = Gantt.EffectiveOptions.Text(CultureInfo.CurrentUICulture, static x => x.UnreadCellsFormat);
            result = result with { Reason = MusselGanttOptions.Fill(format.Length > 0 ? format : "{0}", unread.ToString(CultureInfo.InvariantCulture)) };
        }

        return result with { Id = created };
    }

    private CommitPlan PlanCells(IReadOnlyList<CellWrite> writes, long? startVersion, bool strict, GanttOperation? correction, List<GanttCellInput> applied, out int unread, out string? created)
    {
        unread = 0;
        created = null;
        var current = Gantt.Snapshot;
        if (ReadOnly || (ByResource && writes.Any(static x => x.TaskId is null)))
        {
            return new CommitPlan(Reason(GanttReasonKind.NotAllowed), null, null);
        }

        if ((startVersion is { } version) && (writes[0].TaskId is { } staleId) && Stale(staleId, writes[0].Column.Kind, version))
        {
            return new CommitPlan(Reason(GanttReasonKind.Changed), null, null);
        }

        GanttReason? refused = null;
        var skipped = 0;
        var made = new List<string>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        GanttPreview preview;
        try
        {
            preview = Gantt.Preview(editor =>
            {
                var rows = new Dictionary<int, string>();
                foreach (var row in writes.GroupBy(static x => (x.TaskId, x.NewRow)))
                {
                    var id = row.Key.TaskId ?? (rows.TryGetValue(row.Key.NewRow, out var existing) ? existing : rows[row.Key.NewRow] = AddRowTask(editor, current, made));
                    foreach (var write in row.OrderBy(static x => Rank(x.Column.Kind)))
                    {
                        var task = editor.Find(id)!;
                        if (!CanWrite(editor.IsGroup(id), write.Column.Kind, PermissionsOf(task)))
                        {
                            if (strict)
                            {
                                refused = Reason(GanttReasonKind.NotAllowed);
                                return;
                            }

                            continue;
                        }

                        GanttReason? reason;
                        try
                        {
                            reason = WriteCell(editor, task, write.Column.Kind, write.Text, current, names, row.Key.TaskId is null);
                        }
                        catch (GanttException ex)
                        {
                            reason = ex.Reason ?? new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [write.Text.Trim()] };
                        }

                        if (reason is not null)
                        {
                            if (strict)
                            {
                                refused = reason;
                                return;
                            }

                            skipped++;
                            continue;
                        }

                        applied.Add(new GanttCellInput(id, write.Column.Id, write.Text));
                    }
                }

                Correct(editor, correction, current);
            });
        }
        catch (GanttException ex)
        {
            return new CommitPlan(ex.Reason ?? new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [writes[0].Text.Trim()] }, null, null);
        }

        unread = skipped;
        if ((refused ?? preview.Refusal) is { } refusal)
        {
            return new CommitPlan(refusal, null, null);
        }

        created = made.Count > 0 ? made[0] : null;
        return new CommitPlan(null, preview, created);
    }

    private bool Stale(string id, GanttColumnKind kind, long version) => kind switch
    {
        GanttColumnKind.Duration or GanttColumnKind.Start or GanttColumnKind.Finish => stamps.DatesChanged(id, version),
        GanttColumnKind.Progress => stamps.ProgressChanged(id, version),
        GanttColumnKind.Predecessors => stamps.PredecessorsChanged(id, version),
        _ => stamps.OtherChanged(id, version)
    };

    private string AddRowTask(SnapshotEditor editor, GanttSnapshot current, List<string> made)
    {
        var above = made.Count > 0 ? editor.Find(made[^1]) : LastShownTask(current);
        var day = current.AddWorkingDays(above is { } shown ? Dates.StartDay(shown) : today, 0);
        var task = new GanttTask { Id = Gantt.NewTaskId(), Name = string.Empty, Start = current.Work.DayStart(day), Finish = current.Work.DayEnd(day), ParentId = above?.ParentId };
        editor.AddTask(task, null);
        made.Add(task.Id);
        return task.Id;
    }

    private GanttReason? ReadCellTime(string text, DateOnly reference, DateTime? current, Func<DateOnly, DateTime> place, out DateTime value)
    {
        if (!Hourly)
        {
            var dated = TextFormats.ReadDate(text, language, reference, out var day);
            value = dated is not null ? default : (current is { } kept) && (day == reference) ? kept : place(day);
            return dated;
        }

        var reason = TextFormats.ReadDateTime(text, language, reference, out var date, out var time);
        value = reason is not null ? default : time is { } timeOfDay ? Dates.Add(date.ToDateTime(TimeOnly.MinValue), timeOfDay) : place(date);
        return reason;
    }

    private GanttReason? WriteCell(SnapshotEditor editor, GanttTask task, GanttColumnKind kind, string text, GanttSnapshot current, Dictionary<string, string> names, bool fresh)
    {
        switch (kind)
        {
            case GanttColumnKind.Name:
                editor.ReplaceTask(task with { Name = text.ReplaceLineEndings(string.Empty) });
                return null;
            case GanttColumnKind.Notes:
                editor.ReplaceTask(task with { Notes = text.Length == 0 ? null : text });
                return null;
            case GanttColumnKind.Mode:
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                if (ReadMode(text) is not { } mode)
                {
                    return new GanttReason(GanttReasonKind.Unreadable) { Arguments = [text.Trim()] };
                }

                editor.ReplaceTask(task with { Mode = mode });
                return null;
            case GanttColumnKind.Resources:
            {
                var reason = ReadResources(editor, text, current, names, task.Assignments, out var assignments);
                if (reason is null)
                {
                    editor.ReplaceTask(task with { Assignments = assignments });
                }

                return reason;
            }

            case GanttColumnKind.Calendar:
            {
                if (text.Trim().Length == 0)
                {
                    editor.ReplaceTask(task with { CalendarId = null });
                    return null;
                }

                if (FindCalendarId(text, current) is not { } calendarId)
                {
                    return new GanttReason(GanttReasonKind.Unreadable) { Arguments = [text.Trim()] };
                }

                editor.ReplaceTask(task with { CalendarId = calendarId });
                return null;
            }

            case GanttColumnKind.IgnoreResourceCalendars:
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                if (ReadYesNo(text) is not { } ignore)
                {
                    return new GanttReason(GanttReasonKind.Unreadable) { Arguments = [text.Trim()] };
                }

                editor.ReplaceTask(task with { IgnoreResourceCalendars = ignore });
                return null;
            case GanttColumnKind.Progress:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var reason = TextFormats.ReadProgress(text, language, out var progress);
                if (reason is null)
                {
                    editor.SetProgress(task.Id, progress);
                }

                return reason;
            }

            case GanttColumnKind.Duration:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var reason = TextFormats.ReadDuration(text, language, ShownDurationUnit, out var value, out var unit);
                if (reason is not null)
                {
                    return reason;
                }

                if (unit == GanttDurationUnit.WorkingDays)
                {
                    editor.SetDuration(task.Id, value);
                }
                else
                {
                    var minutes = unit == GanttDurationUnit.WorkingHours ? value * 60 : value;
                    editor.SetWorkingTime(task.Id, TimeSpan.FromMinutes(Math.Round(minutes, MidpointRounding.AwayFromZero)));
                }

                return reason;
            }

            case GanttColumnKind.Start:
            case GanttColumnKind.Finish:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                var start = kind == GanttColumnKind.Start;
                var work = editor.WorkOf(task, false);
                var end = !start || (task.Kind == GanttTaskKind.Milestone);
                var reason = ReadCellTime(text, fresh ? today : start ? Dates.StartDay(task) : Dates.FinishDay(task), fresh ? null : start ? task.Start : task.Finish, date => work.Place(date, end), out var time);
                if (reason is not null)
                {
                    return reason;
                }

                if (task.Kind == GanttTaskKind.Milestone)
                {
                    editor.SetDates(task.Id, time, time);
                }
                else if (start)
                {
                    editor.SetStart(task.Id, time);
                }
                else if (Hourly ? time < task.Start : Dates.EndDay(time) < Dates.StartDay(task))
                {
                    return Reason(GanttReasonKind.FinishBeforeStart);
                }
                else
                {
                    editor.SetFinish(task.Id, time);
                }

                return null;
            }

            case GanttColumnKind.Deadline:
            {
                if (text.Trim().Length == 0)
                {
                    editor.ReplaceTask(task with { Deadline = null });
                    return null;
                }

                var work = editor.WorkOf(task, editor.IsGroup(task.Id));
                var reason = ReadCellTime(text, fresh ? today : task.Deadline is { } deadline ? Dates.EndDay(deadline) : Dates.FinishDay(task), fresh ? null : task.Deadline, work.DayEnd, out var time);
                if (reason is null)
                {
                    editor.ReplaceTask(task with { Deadline = time });
                }

                return reason;
            }

            case GanttColumnKind.Constraint:
            {
                if (text.Trim().Length == 0)
                {
                    editor.ReplaceTask(task with { Constraint = null });
                    return null;
                }

                if (ReadConstraintType(text) is not { } type)
                {
                    return new GanttReason(GanttReasonKind.Unreadable) { Arguments = [text.Trim()] };
                }

                if (task.Constraint?.Type != type)
                {
                    var date = ConstraintRules.EndOf(type) == GanttTaskEnd.Start ? task.Start : task.Finish;
                    editor.ReplaceTask(task with { Constraint = new GanttConstraint(type, date) });
                }

                return null;
            }

            case GanttColumnKind.ConstraintDate:
            {
                if (text.Trim().Length == 0)
                {
                    return null;
                }

                if (task.Constraint is not { } constraint)
                {
                    return Reason(GanttReasonKind.NotAllowed);
                }

                var finish = ConstraintRules.AtFinish(constraint.Type, task.Kind == GanttTaskKind.Milestone);
                var work = editor.WorkOf(task, false);
                var reason = ReadCellTime(text, fresh ? today : Dates.ConstraintDay(constraint, task.Kind == GanttTaskKind.Milestone), fresh ? null : constraint.Date, date => work.Place(date, finish), out var time);
                if (reason is null)
                {
                    editor.ReplaceTask(task with { Constraint = constraint with { Date = time } });
                }

                return reason;
            }

            case GanttColumnKind.Predecessors:
            {
                var (dependencies, reason) = TextFormats.ReadPredecessors(current, task.Id, text, Numbering, language);
                if (reason is null)
                {
                    editor.SetPredecessors(task.Id, dependencies);
                }

                return reason;
            }

            default:
                return Reason(GanttReasonKind.NotAllowed);
        }
    }

    private GanttTaskMode? ReadMode(string text)
    {
        var value = TextReading.ToHalfwidth(text).Trim();
        var options = Gantt.EffectiveOptions;
        foreach (var mode in Enum.GetValues<GanttTaskMode>())
        {
            if (String.Equals(value, options.ModeName(mode, uiCulture), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, GanttTexts.English.Modes.GetValueOrDefault(mode), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, mode.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return mode;
            }
        }

        return null;
    }

    private GanttConstraintType? ReadConstraintType(string text)
    {
        var value = TextReading.ToHalfwidth(text).Trim();
        var options = Gantt.EffectiveOptions;
        foreach (var type in Enum.GetValues<GanttConstraintType>())
        {
            if (String.Equals(value, options.ConstraintTypeName(type, uiCulture), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, GanttTexts.English.ConstraintTypes.GetValueOrDefault(type), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, type.ToString(), StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value, ConstraintAbbreviation(type), StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        return null;
    }

    private static string ConstraintAbbreviation(GanttConstraintType type) => type switch
    {
        GanttConstraintType.StartNoEarlierThan => "SNET",
        GanttConstraintType.StartNoLaterThan => "SNLT",
        GanttConstraintType.FinishNoEarlierThan => "FNET",
        GanttConstraintType.FinishNoLaterThan => "FNLT",
        GanttConstraintType.MustStartOn => "MSO",
        _ => "MFO"
    };

    private static (string Name, string? Units) SplitUnits(string item)
    {
        var open = item.AsSpan().LastIndexOfAny('[', '［');
        return (open > 0) && (item[^1] is ']' or '］') ? (item[..open].TrimEnd(), item[(open + 1)..^1]) : (item, null);
    }

    private static string? FindResourceId(string name, GanttSnapshot current, Dictionary<string, string> names)
    {
        var key = TextReading.ToHalfwidth(name).ToUpperInvariant();
        if (!names.TryGetValue(key, out var id))
        {
            id = current.Resources.FirstOrDefault(x => String.Equals(TextReading.ToHalfwidth(x.Name).ToUpperInvariant(), key, StringComparison.Ordinal))?.Id;
            if (id is not null)
            {
                names[key] = id;
            }
        }

        return id;
    }

    private static string? FindCalendarId(string text, GanttSnapshot current)
    {
        var key = TextReading.ToHalfwidth(text).Trim().ToUpperInvariant();
        return current.Calendars.FirstOrDefault(x => String.Equals(TextReading.ToHalfwidth(CalendarName(x)).ToUpperInvariant(), key, StringComparison.Ordinal))?.Id;
    }

    private static int KeptUnits(ImmutableArray<GanttAssignment> kept, string id)
    {
        foreach (var assignment in kept)
        {
            if (String.Equals(assignment.ResourceId, id, StringComparison.Ordinal))
            {
                return assignment.Units;
            }
        }

        return 100;
    }

    private GanttReason? ReadResources(SnapshotEditor editor, string text, GanttSnapshot current, Dictionary<string, string> names, ImmutableArray<GanttAssignment> kept, out ImmutableArray<GanttAssignment> assignments)
    {
        assignments = [];
        var items = new List<(string Name, int? Units)>();
        foreach (var item in TextFormats.SplitList(text, language))
        {
            if ((FindResourceId(item, current, names) is null) && (SplitUnits(item) is (var name, { } written)))
            {
                var reason = TextFormats.ReadUnits(written, language, out var units);
                if (reason is not null)
                {
                    return reason;
                }

                items.Add((name, units));
            }
            else
            {
                items.Add((item, null));
            }
        }

        var builder = ImmutableArray.CreateBuilder<GanttAssignment>(items.Count);
        foreach (var (name, units) in items)
        {
            var id = FindResourceId(name, current, names);
            if (id is null)
            {
                id = Gantt.NewResourceId();
                editor.AddResource(new GanttResource { Id = id, Name = name }, null);
                names[TextReading.ToHalfwidth(name).ToUpperInvariant()] = id;
            }

            if (builder.Any(x => String.Equals(x.ResourceId, id, StringComparison.Ordinal)))
            {
                continue;
            }

            builder.Add(new GanttAssignment(id, units ?? KeptUnits(kept, id)));
        }

        assignments = builder.ToImmutable();
        return null;
    }

    private bool? ReadYesNo(string text)
    {
        var value = TextReading.ToHalfwidth(text).Trim();
        if (String.Equals(value, yesText, StringComparison.OrdinalIgnoreCase) || String.Equals(value, GanttTexts.English.YesText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return String.Equals(value, noText, StringComparison.OrdinalIgnoreCase) || String.Equals(value, GanttTexts.English.NoText, StringComparison.OrdinalIgnoreCase) ? false : null;
    }

    private sealed record CellWrite(string? TaskId, int NewRow, GanttColumn Column, string Text);
}
