namespace MusselGantt;

using System.Collections.Immutable;
using System.Text;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private static readonly object TotalKey = new();

    private static readonly object EmptyKey = new();

    private static readonly object UnassignedKey = new();

    private static readonly object ResourceKey = new();

    private readonly Dictionary<object, TableRowData> rowVariants = [];

    private readonly Dictionary<string, bool> overallocations = new(StringComparer.Ordinal);

    private object? overallocationsKey;

    private ImmutableDictionary<string, GanttTaskColor> resourceColors = [];

    private object? resourceColorsKey;

    private static readonly TableRowData EmptyRowData = new(RowKind.Empty, null, string.Empty, 0, false, string.Empty) { Permissions = GanttTaskPermissions.All };

    private TableRowData? previousTotalRow;

    private IReadOnlyList<string> headerTexts = [];

    private object? headerTextsKey;

    private RenderFragment TableHead => builder =>
    {
        var key = (viewColumns, Gantt.EffectiveOptions, uiCulture.Name);
        if (!Equals(key, headerTextsKey))
        {
            headerTextsKey = key;
            headerTexts = [.. viewColumns.Shown.Select(HeaderText)];
        }

        builder.OpenComponent<GanttTableHead>(0);
        builder.AddComponentParameter(1, nameof(GanttTableHead.Columns), viewColumns);
        builder.AddComponentParameter(2, nameof(GanttTableHead.Texts), headerTexts);
        builder.CloseComponent();
    };

    private RenderFragment TableRows => builder =>
    {
        if (layout.Count == 0)
        {
            return;
        }

        for (var block = FirstBlock; block <= LastBlock; block++)
        {
            builder.OpenComponent<GanttTableBlock>(0);
            builder.SetKey(block);
            builder.AddComponentParameter(1, nameof(GanttTableBlock.Rows), TableBlock(block));
            builder.AddComponentParameter(2, nameof(GanttTableBlock.Columns), viewColumns);
            builder.CloseComponent();
        }
    };

    private object KeyOf(int index) => layout[index] switch
    {
        RowLayout.TotalRow => TotalKey,
        RowLayout.EmptyRow => EmptyKey,
        RowLayout.UnassignedRow => UnassignedKey,
        RowLayout.ResourceRow => (ResourceKey, snapshot.Resources[layout.ResourceAt(index)].Id),
        var row when layout.ByResource => (ResourceIdAt(index), snapshot.Tasks[row].Id),
        var row => snapshot.Tasks[row].Id
    };

    private string ResourceIdAt(int index) => layout.ResourceAt(index) is >= 0 and var resource ? snapshot.Resources[resource].Id : string.Empty;

    private int RowTop(int index) => layout.Top(index) * RowHeight;

    private int RowSpan(int index) => layout.UnitsAt(index) * RowHeight;

    private TableBlockRow[] TableBlock(int block)
    {
        var first = block * BlockSize;
        var last = Math.Min(layout.Count - 1, first + BlockSize - 1);
        var rows = new TableBlockRow[last - first + 1];
        for (var index = first; index <= last; index++)
        {
            var data = TableRow(index);
            var expanded = data.Kind == RowKind.Resource ? !collapsedResources.Contains(data.ResourceId!) : (data.Task is not { } task) || !collapsed.Contains(task.Id);
            var units = layout.UnitsAt(index);
            rows[index - first] = new TableBlockRow(data, index, expanded, KeyOf(index), RowTop(index), units > 1 ? units * RowHeight : 0);
        }

        return rows;
    }

    internal string HeaderText(GanttColumn column) =>
        column.Header ?? (column.Kind == GanttColumnKind.Custom ? column.Id : Gantt.EffectiveOptions.ColumnName(column.Kind, uiCulture));

    private static string FirstLine(string? text)
    {
        if (String.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var end = text.AsSpan().IndexOfAny('\r', '\n');
        return end < 0 ? text : text[..end];
    }

    private TableRowData TableRow(int index)
    {
        var row = layout[index];
        if (row == RowLayout.EmptyRow)
        {
            return EmptyRowData;
        }

        if (row == RowLayout.TotalRow)
        {
            if (totalRow is null)
            {
                var created = CreateTotalRow();
                totalRow = (previousTotalRow is { } previous) && previous.Equals(created) ? previous : created;
                previousTotalRow = totalRow;
            }

            return totalRow;
        }

        if (row < 0)
        {
            return ResourceTableRow(index);
        }

        var data = TaskTableRow(row);
        return layout.ByResource ? Variant(KeyOf(index), data with { Level = layout.LevelAt(index), ResourceId = ResourceIdAt(index) }) : data;
    }

    private TableRowData TaskTableRow(int row)
    {
        var task = snapshot.Tasks[row];
        if (!tableRows.TryGetValue(task.Id, out var data))
        {
            data = CreateTableRow(task, row);
            if (previousTableRows.TryGetValue(task.Id, out var last) && last.Equals(data))
            {
                data = last;
            }

            tableRows[task.Id] = data;
        }

        return data;
    }

    private TableRowData Variant(object key, TableRowData created)
    {
        if (rowVariants.TryGetValue(key, out var cached) && cached.Equals(created))
        {
            return cached;
        }

        if (rowVariants.Count > (4 * layout.Count) + BlockSize)
        {
            rowVariants.Clear();
        }

        rowVariants[key] = created;
        return created;
    }

    private TableRowData ResourceTableRow(int index)
    {
        var resourceIndex = layout.ResourceAt(index);
        if (resourceIndex < 0)
        {
            return Variant(UnassignedKey, new TableRowData(RowKind.Unassigned, null, string.Empty, layout.LevelAt(index), true, Gantt.EffectiveOptions.UnassignedRowName(uiCulture)) { ResourceId = string.Empty });
        }

        var resource = snapshot.Resources[resourceIndex];
        return Variant(KeyOf(index), new TableRowData(RowKind.Resource, null, string.Empty, layout.LevelAt(index), true, resource.Name)
        {
            Toggle = layout.IsParentAt(index),
            ResourceId = resource.Id,
            Overallocated = OverallocatedInView(resource.Id),
            Color = ResourceColor(resource.Id)
        });
    }

    private string? ResourceColor(string resourceId)
    {
        var size = PaletteSize;
        if (!Equals(resourceColorsKey, (snapshot, size)))
        {
            resourceColorsKey = (snapshot, size);
            resourceColors = snapshot.GetResourceColors(size);
        }

        return resourceColors.TryGetValue(resourceId, out var color) ? ColorValue(color) : null;
    }

    private bool OverallocatedInView(string resourceId)
    {
        var key = (snapshot, FirstDay, LastDay);
        if (!Equals(key, overallocationsKey))
        {
            overallocationsKey = key;
            overallocations.Clear();
        }

        if (!overallocations.TryGetValue(resourceId, out var over))
        {
            over = OverallocatedIn(resourceId, FirstDay, LastDay);
            overallocations[resourceId] = over;
        }

        return over;
    }

    private bool OverallocatedIn(string resourceId, int firstDay, int lastDay)
    {
        var start = Axis.DateAt(firstDay).ToDateTime(TimeOnly.MinValue);
        var end = Dates.Add(Axis.DateAt(lastDay).ToDateTime(TimeOnly.MinValue), TimeSpan.FromDays(1));
        return snapshot.GetResourceLoad(resourceId, start, end).Overallocated;
    }

    private TableRowData CreateTableRow(GanttTask task, int row)
    {
        var group = snapshot.SizeAt(row) > 1;
        var violations = group ? [] : snapshot.GetTaskViolations(task.Id);
        var compared = viewColumns.HasBaseline ? ComparisonOf() : null;
        var baseline = compared?.GetBaseline(task.Id);
        var variance = compared?.GetVariance(task.Id);
        var constraint = group ? null : task.Constraint;
        var milestone = task.Kind == GanttTaskKind.Milestone;
        var startDay = Dates.StartDay(task);
        var finishDay = Dates.FinishDay(task);
        var deadlineDay = task.Deadline is { } due ? Dates.EndDay(due) : (DateOnly?)null;
        var constraintDay = constraint is { } fixedDate ? Dates.ConstraintDay(fixedDate, milestone) : (DateOnly?)null;
        var constraintEnd = constraint is { } typed ? ConstraintRules.AtFinish(typed.Type, milestone) : milestone;
        return new TableRowData(RowKind.Task, task, TextFormats.Number(snapshot, task.Id, Numbering), snapshot.LevelAt(row), group, task.Name)
        {
            Toggle = group && layout.CanToggle(row),
            Duration = DurationText(snapshot.DurationAt(row), snapshot.WorkAt(row).WorkingTime(task.Start, task.Finish)),
            Start = DateTimeText(task.Start, milestone),
            Finish = DateTimeText(task.Finish, true),
            Predecessors = TextFormats.Predecessors(snapshot, task.Id, Numbering, language),
            Resources = TextFormats.Resources(snapshot, task, language),
            Progress = task.Progress,
            Manual = task.Mode == GanttTaskMode.Manual,
            Asap = task.Mode == GanttTaskMode.AsSoonAsPossible,
            Notes = FirstLine(task.Notes),
            NotesText = task.Notes ?? string.Empty,
            Slack = SlackText(task.Id),
            BaselineStart = baseline is null ? string.Empty : DateTimeText(baseline.Start, baseline.Kind == GanttTaskKind.Milestone),
            BaselineFinish = baseline is null ? string.Empty : DateTimeText(baseline.Finish, true),
            StartVariance = variance is { } start ? TextFormats.Variance(start.Start, language) : string.Empty,
            FinishVariance = variance is { } finish ? TextFormats.Variance(finish.Finish, language) : string.Empty,
            Deadline = task.Deadline is { } deadline ? DateTimeText(deadline, true) : string.Empty,
            DeadlineEdit = task.Deadline is { } edit ? EditDateTime(edit, true) : string.Empty,
            DeadlineDay = (deadlineDay ?? finishDay).DayNumber,
            DeadlineClock = Hourly ? TextFormats.ClockText(task.Deadline ?? task.Finish, true) : null,
            DeadlineIssue = MissedText(task),
            Constraint = constraint is { } shown ? Gantt.EffectiveOptions.ConstraintTypeName(shown.Type, uiCulture) : string.Empty,
            ConstraintDate = constraint is { } dated ? DateTimeText(dated.Date, constraintEnd) : string.Empty,
            ConstraintDateEdit = constraint is { } edited ? EditDateTime(edited.Date, constraintEnd) : string.Empty,
            ConstraintDay = (constraintDay ?? startDay).DayNumber,
            ConstraintClock = Hourly ? TextFormats.ClockText(constraint?.Date ?? task.Start, constraintEnd) : null,
            Calendar = CalendarText(snapshot, task),
            IgnoreResourceCalendars = IgnoreText(snapshot, task),
            ModeText = Gantt.EffectiveOptions.ModeName(task.Mode, uiCulture),
            StartEdit = EditDateTime(task.Start, milestone),
            FinishEdit = EditDateTime(task.Finish, true),
            StartDay = startDay.DayNumber,
            FinishDay = finishDay.DayNumber,
            StartClock = Hourly ? TextFormats.ClockText(task.Start, milestone) : null,
            FinishClock = Hourly ? TextFormats.ClockText(task.Finish, true) : null,
            Position = snapshot.PositionAt(row),
            SetSize = snapshot.SiblingCountAt(row),
            Permissions = PermissionsOf(task),
            StartIssue = Issues(violations, GanttTaskEnd.Start),
            FinishIssue = Issues(violations, GanttTaskEnd.Finish),
            Late = LateLine(ShowLateTasks && (progressAsOf is { } asOf) ? snapshot.ScheduleAt(row, asOf) : null),
            Tentative = TentativeOf(task, row),
            Color = colors.TryGetValue(task.Id, out var color) ? ColorValue(color) : null,
            Classes = ClassesOf(task, row)
        };
    }

    internal string EditDate(DateOnly date) => TextFormats.EditDate(date, language);

    private string SlackText(string taskId) =>
        viewColumns.HasSlack && (CriticalPathOf().Path.GetSlack(taskId) is { } days) ? DurationText(days) : string.Empty;

    private TableRowData CreateTotalRow()
    {
        var options = Gantt.EffectiveOptions;
        var data = new TableRowData(RowKind.Total, null, "0", 0, true, options.TotalRowName(uiCulture)) { Progress = snapshot.Progress, Classes = TaskClasses.Join(null, snapshot.Progress, null, false) };
        if ((snapshot.Start is { } start) && (snapshot.Finish is { } finish))
        {
            var status = progressAsOf is { } asOf ? snapshot.GetScheduleStatus(asOf) : null;
            data = data with
            {
                Duration = DurationText(snapshot.Work.Days(start, finish), snapshot.Work.WorkingTime(start, finish)),
                Start = DateTimeText(start, false),
                Finish = DateTimeText(finish, true),
                Late = LateLine(status),
                Classes = TaskClasses.Join(null, snapshot.Progress, status?.State, false)
            };
        }

        return data;
    }

    private string? Issues(ImmutableArray<GanttViolation> violations, GanttTaskEnd end)
    {
        StringBuilder? builder = null;
        foreach (var violation in violations)
        {
            if (violation.End != end)
            {
                continue;
            }

            builder = builder is null ? new StringBuilder() : builder.Append('\n');
            builder.Append(ViolationText(violation));
        }

        return builder?.ToString();
    }

    private string ViolationText(GanttViolation violation)
    {
        var options = Gantt.EffectiveOptions;
        var required = violation.Required == DateTime.MaxValue ? string.Empty : DateTimeText(violation.Required, (violation.End != GanttTaskEnd.Start) || (snapshot.Find(violation.TaskId)?.Kind == GanttTaskKind.Milestone));
        if (violation.Dependency is { } dependency)
        {
            return TextFormats.Fill(options.ViolationText(violation.End, uiCulture) ?? "{0} {1}", required, TextFormats.Dependency(snapshot, dependency, Numbering, language));
        }

        var type = violation.Constraint!.Value.Type;
        return TextFormats.Fill(options.ConstraintViolationText(type, uiCulture) ?? "{0} {1}", required, options.ConstraintTypeName(type, uiCulture));
    }
}
