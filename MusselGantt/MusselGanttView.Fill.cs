namespace MusselGantt;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const int MaxAddedRows = 1000;

    [Parameter]
    public bool FillHandleEnabled { get; set; } = true;

    [Parameter]
    public EventCallback<GanttFillingEventArgs> Filling { get; set; }

    internal Task<ScriptCommitResult> FillAsync(int fromRow, int toRow, string fromColumn, string toColumn, int targetRow, bool toggled, int stamp, int rejectionsSeen, GanttSelection? selection)
    {
        if (stamp != rowStamp)
        {
            return RowsChangedAsync(GanttOperation.Fill, rejectionsSeen);
        }

        var top = Math.Min(fromRow, toRow);
        var bottom = Math.Max(fromRow, toRow);
        var down = targetRow > bottom;
        var targets = down ? TaskRows(bottom + 1, targetRow) : targetRow < top ? TaskRows(targetRow, top - 1) : [];
        var added = down && !ReadOnly && !ByResource && Gantt.CanChangeTasks ? Math.Clamp(targetRow - LastTaskRow(), 0, MaxAddedRows) : 0;
        var fill = new FillRange(TaskRows(top, bottom).ConvertAll(static x => x.Id), targets.ConvertAll(static x => x.Id), added, ColumnRange(fromColumn, toColumn), down, toggled);
        if (!FillHandleEnabled || ReadOnly || (fill.Sources.Count == 0) || (fill.Columns.Count == 0) || (fill.Targets.Count + fill.Added == 0))
        {
            return Task.FromResult(new ScriptCommitResult(false, Gantt.Snapshot.Version, null, rejections));
        }

        GanttFillingEventArgs? filling = null;
        return CommitCellsAsync(
            GanttOperation.Fill,
            () => FillWrites(fill, filling?.Values),
            null,
            false,
            true,
            rejectionsSeen,
            selection,
            async () =>
            {
                filling = new GanttFillingEventArgs(fill.Sources, fill.Targets, fill.Added, [.. fill.Columns.Select(static x => x.Id)], toggled);
                await Filling.InvokeAsync(filling).ConfigureAwait(true);
                return Canceled(filling.Cancel, filling.Reason);
            });
    }

    private static string? Given(IReadOnlyList<IReadOnlyList<string?>> values, int slot, int column) =>
        (slot < values.Count) && (column < values[slot].Count) ? values[slot][column] : null;

    private int LastTaskRow()
    {
        for (var i = layout.Count - 1; i >= 0; i--)
        {
            if (layout[i] >= 0)
            {
                return i;
            }
        }

        return -1;
    }

    private List<CellWrite>? FillWrites(FillRange fill, IReadOnlyList<IReadOnlyList<string?>>? values)
    {
        var current = Gantt.Snapshot;
        if (!fill.Sources.TrueForAll(current.Contains) || !fill.Targets.TrueForAll(current.Contains))
        {
            return null;
        }

        var series = values is null ? fill.Columns.ConvertAll(x => FillColumn(current, fill, x)) : null;
        var writes = new List<CellWrite>();
        for (var slot = 0; slot < fill.Targets.Count + fill.Added; slot++)
        {
            for (var c = 0; c < fill.Columns.Count; c++)
            {
                var text = series is not null ? series[c](fill.Position(slot)) : Given(values!, slot, c);
                if (text is not null)
                {
                    writes.Add(slot < fill.Targets.Count ? new CellWrite(fill.Targets[slot], 0, fill.Columns[c], text) : new CellWrite(null, slot - fill.Targets.Count, fill.Columns[c], text));
                }
            }
        }

        return writes;
    }

    private Func<int, string?> FillColumn(GanttSnapshot current, FillRange fill, GanttColumn column)
    {
        var tasks = fill.Sources.ConvertAll(x => current.Find(x)!);
        string? Copy(int position) => WritableText(current, tasks[FillSeries.Mod(position, tasks.Count)], column.Kind);
        switch (column.Kind)
        {
            case GanttColumnKind.Name:
                return FillSeries.Texts([.. tasks.Select(static x => x.Name)], fill.Toggled) ?? Copy;
            case GanttColumnKind.Notes:
                return FillSeries.Texts([.. tasks.Select(static x => x.Notes ?? string.Empty)], fill.Toggled) ?? Copy;
            case GanttColumnKind.Duration:
            {
                var unit = ShownDurationUnit;
                var values = tasks.Select(x => unit switch
                {
                    GanttDurationUnit.WorkingHours => (decimal)current.GetWorkingTime(x.Id).TotalHours,
                    GanttDurationUnit.WorkingMinutes => (decimal)current.GetWorkingTime(x.Id).TotalMinutes,
                    _ => (decimal)current.GetDuration(x.Id)
                });
                return Rounded(FillSeries.Numbers([.. values], fill.Toggled), 2, (int)TextFormats.DurationLimit(unit), x => TextFormats.Duration((double)x, unit, language)) ?? Copy;
            }

            case GanttColumnKind.Progress:
                return Rounded(FillSeries.Numbers([.. tasks.Select(static x => (decimal)x.Progress)], fill.Toggled), 0, 100, static x => ((int)x).ToString(CultureInfo.InvariantCulture)) ?? Copy;
            case GanttColumnKind.Start:
            case GanttColumnKind.Finish:
            case GanttColumnKind.Deadline:
            case GanttColumnKind.ConstraintDate:
            {
                var dates = new DateOnly[tasks.Count];
                for (var i = 0; i < tasks.Count; i++)
                {
                    var task = tasks[i];
                    DateOnly? source = column.Kind switch
                    {
                        GanttColumnKind.Start => Dates.StartDay(task),
                        GanttColumnKind.Finish => Dates.FinishDay(task),
                        GanttColumnKind.Deadline => task.Deadline is { } deadline ? Dates.EndDay(deadline) : null,
                        _ => !current.HasChildren(task.Id) && (task.Constraint is { } constraint) ? Dates.ConstraintDay(constraint, task.Kind == GanttTaskKind.Milestone) : null
                    };
                    if (source is not { } date)
                    {
                        return Copy;
                    }

                    dates[i] = date;
                }

                var work = current.Work;
                var days = FillSeries.Days(dates, fill.Toggled, work.Between, work.Add);
                if (days is null)
                {
                    return Copy;
                }

                if (!Hourly)
                {
                    return position => days(position) is { } day ? EditDate(day) : null;
                }

                var clocks = tasks.ConvertAll(task => column.Kind switch
                {
                    GanttColumnKind.Start => TextFormats.ClockText(task.Start, task.Kind == GanttTaskKind.Milestone),
                    GanttColumnKind.Finish => TextFormats.ClockText(task.Finish, true),
                    GanttColumnKind.Deadline => TextFormats.ClockText(task.Deadline!.Value, true),
                    _ => TextFormats.ClockText(task.Constraint!.Value.Date, ConstraintRules.AtFinish(task.Constraint.Value.Type, task.Kind == GanttTaskKind.Milestone))
                });
                return position => days(position) is { } day ? EditDate(day) + " " + clocks[FillSeries.Mod(position, clocks.Count)] : null;
            }

            case GanttColumnKind.Predecessors:
                return fill.Toggled ? Copy : RelativePredecessors(current, tasks) ?? Copy;
            default:
                return Copy;
        }
    }

    private static Func<int, string?>? Rounded(Func<int, decimal?>? series, int decimals, int max, Func<decimal, string> format)
    {
        if (series is null)
        {
            return null;
        }

        return position => (series(position) is { } value) && (Math.Round(value, decimals, MidpointRounding.AwayFromZero) is var rounded and >= 0) && (rounded <= max) ? format(rounded) : null;
    }

    private Func<int, string?>? RelativePredecessors(GanttSnapshot current, List<GanttTask> tasks)
    {
        var shown = ShownLayout(current);
        var ids = new List<string>(shown.Count);
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < shown.Count; i++)
        {
            if (shown[i] >= 0)
            {
                rows[current.Tasks[shown[i]].Id] = ids.Count;
                ids.Add(current.Tasks[shown[i]].Id);
            }
        }

        if (!tasks.TrueForAll(x => rows.ContainsKey(x.Id)))
        {
            return null;
        }

        var patterns = tasks.ConvertAll(task => current.GetPredecessors(task.Id)
            .Where(x => rows.ContainsKey(x.PredecessorId))
            .Select(x => (Offset: rows[x.PredecessorId] - rows[task.Id], Dependency: x))
            .ToList());
        var first = rows[tasks[0].Id];
        var parentId = LastShownTask(current)?.ParentId;
        return position =>
        {
            var pattern = patterns[FillSeries.Mod(position, patterns.Count)];
            var row = first + position;
            var targetId = row < ids.Count ? ids[row] : null;
            var family = new HashSet<string>(StringComparer.Ordinal);
            for (var id = targetId is null ? parentId : current.Find(targetId)!.ParentId; id is not null; id = current.Find(id)?.ParentId)
            {
                family.Add(id);
            }

            var list = new List<GanttDependency>(pattern.Count);
            foreach (var (offset, dependency) in pattern)
            {
                var at = row + offset;
                if ((at >= 0) && (at < ids.Count) && (at != row) && !family.Contains(ids[at]))
                {
                    list.Add(dependency with { PredecessorId = ids[at], SuccessorId = targetId ?? string.Empty });
                }
            }

            return (pattern.Count > 0) && (list.Count == 0) ? null : TextFormats.Predecessors(current, list, Numbering, language);
        };
    }

    private string? WritableText(GanttSnapshot current, GanttTask task, GanttColumnKind kind) => kind switch
    {
        GanttColumnKind.Name => task.Name,
        GanttColumnKind.Duration => DurationText(current.GetDuration(task.Id), current.GetWorkingTime(task.Id)),
        GanttColumnKind.Start => EditDateTime(task.Start, task.Kind == GanttTaskKind.Milestone),
        GanttColumnKind.Finish => EditDateTime(task.Finish, true),
        GanttColumnKind.Predecessors => TextFormats.Predecessors(current, task.Id, Numbering, language),
        GanttColumnKind.Resources => TextFormats.Resources(current, task, language),
        GanttColumnKind.Progress => task.Progress.ToString(CultureInfo.InvariantCulture),
        GanttColumnKind.Mode => Gantt.EffectiveOptions.ModeName(task.Mode, uiCulture),
        GanttColumnKind.Notes => task.Notes ?? string.Empty,
        GanttColumnKind.Deadline => task.Deadline is { } deadline ? EditDateTime(deadline, true) : string.Empty,
        GanttColumnKind.Constraint => (task.Constraint is { } constraint) && !current.HasChildren(task.Id) ? Gantt.EffectiveOptions.ConstraintTypeName(constraint.Type, uiCulture) : string.Empty,
        GanttColumnKind.ConstraintDate => (task.Constraint is { } dated) && !current.HasChildren(task.Id) ? EditDateTime(dated.Date, ConstraintRules.AtFinish(dated.Type, task.Kind == GanttTaskKind.Milestone)) : string.Empty,
        GanttColumnKind.Calendar => CalendarText(current, task),
        GanttColumnKind.IgnoreResourceCalendars => IgnoreText(current, task),
        _ => null
    };

    private sealed record FillRange(List<string> Sources, List<string> Targets, int Added, List<GanttColumn> Columns, bool Down, bool Toggled)
    {
        public int Position(int slot) => Down ? Sources.Count + slot : slot - Targets.Count;
    }
}
