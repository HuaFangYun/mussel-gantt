namespace MusselGantt;

using System.Collections.Immutable;

public sealed record GanttTexts
{
    public static GanttTexts English { get; } = new()
    {
        Reasons = new Dictionary<GanttReasonKind, string>
        {
            [GanttReasonKind.Unreadable] = "The value '{0}' can't be read.",
            [GanttReasonKind.OutOfRange] = "The value '{0}' is out of range.",
            [GanttReasonKind.MissingTask] = "Task {0} doesn't exist.",
            [GanttReasonKind.SelfOrFamily] = "Task {0} is this task, a parent task, or a subtask.",
            [GanttReasonKind.Duplicate] = "There's already a dependency with task {0}.",
            [GanttReasonKind.Cycle] = "This would create a circular dependency.",
            [GanttReasonKind.GroupSuccessor] = "A group can only be the successor in an FS or SS dependency.",
            [GanttReasonKind.FinishBeforeStart] = "The finish date is earlier than the start date.",
            [GanttReasonKind.Changed] = "The schedule has changed. Try again.",
            [GanttReasonKind.Canceled] = "The change was canceled.",
            [GanttReasonKind.NotAllowed] = "This task can't be changed.",
            [GanttReasonKind.TooLarge] = "The image is too large for the browser to draw.",
            [GanttReasonKind.FixedByConstraint] = "This task's date is fixed by its constraint.",
            [GanttReasonKind.FixedByMode] = "The start date can't be changed because the task mode is As Soon As Possible."
        },
        Issues = new Dictionary<GanttIssueKind, string>
        {
            [GanttIssueKind.DuplicateId] = "The ID '{0}' is duplicated.",
            [GanttIssueKind.InvalidParent] = "The parent '{1}' of the task '{0}' is missing or would create a cycle, so the task was moved to the top level.",
            [GanttIssueKind.MilestoneWithChildren] = "The milestone '{0}' has subtasks, so it was changed to a regular task.",
            [GanttIssueKind.MissingDates] = "The dates of the task '{0}' can't be read, so the task was skipped.",
            [GanttIssueKind.InvalidFinish] = "The finish of the task '{0}' is incorrect, so it was set to the start.",
            [GanttIssueKind.InvalidProgress] = "The % complete of the task '{0}' is incorrect, so it was changed to a whole number from 0 to 100.",
            [GanttIssueKind.InvalidDependency] = "The dependency from '{0}' to '{1}' is incorrect, so it was skipped.",
            [GanttIssueKind.DuplicateDependency] = "A duplicate dependency between '{0}' and '{1}' was skipped.",
            [GanttIssueKind.GroupSuccessor] = "The dependency from '{0}' to the group '{1}' isn't an FS or SS dependency, so it was skipped.",
            [GanttIssueKind.Cycle] = "The dependency from '{0}' to '{1}' is circular, so it was skipped.",
            [GanttIssueKind.LagOutOfRange] = "The lag of the dependency from '{0}' to '{1}' was out of range, so it was set to the limit.",
            [GanttIssueKind.InvalidAssignment] = "The assignment of resource '{1}' to task '{0}' is invalid or duplicated, so it was skipped.",
            [GanttIssueKind.InvalidCalendar] = "The calendar '{0}' doesn't exist or is incorrect, so it was corrected or the project calendar was used.",
            [GanttIssueKind.InvalidColor] = "The color '{0}' is incorrect, so it was ignored.",
            [GanttIssueKind.UnreadableData] = "The data of the task '{0}' can't be read as the specified type.",
            [GanttIssueKind.InvalidDeadline] = "The deadline of the task '{0}' can't be read, so it was ignored.",
            [GanttIssueKind.InvalidConstraint] = "The constraint of the task '{0}' can't be read, so it was ignored.",
            [GanttIssueKind.InvalidResourceParent] = "The parent '{1}' of the resource '{0}' is missing or would create a cycle, so the resource was moved to the top level.",
            [GanttIssueKind.InvalidUnits] = "The assignment units or max units of the resource '{0}' are incorrect, so 100% was used."
        },
        Columns = new Dictionary<GanttColumnKind, string>
        {
            [GanttColumnKind.Number] = "#",
            [GanttColumnKind.Name] = "Task Name",
            [GanttColumnKind.Duration] = "Duration",
            [GanttColumnKind.Start] = "Start",
            [GanttColumnKind.Finish] = "Finish",
            [GanttColumnKind.Predecessors] = "Predecessors",
            [GanttColumnKind.Resources] = "Resource Names",
            [GanttColumnKind.Progress] = "% Complete",
            [GanttColumnKind.Mode] = "Task Mode",
            [GanttColumnKind.Notes] = "Notes",
            [GanttColumnKind.Slack] = "Total Slack",
            [GanttColumnKind.BaselineStart] = "Baseline Start",
            [GanttColumnKind.BaselineFinish] = "Baseline Finish",
            [GanttColumnKind.StartVariance] = "Start Variance",
            [GanttColumnKind.FinishVariance] = "Finish Variance",
            [GanttColumnKind.Deadline] = "Deadline",
            [GanttColumnKind.Constraint] = "Constraint Type",
            [GanttColumnKind.ConstraintDate] = "Constraint Date",
            [GanttColumnKind.Calendar] = "Task Calendar",
            [GanttColumnKind.IgnoreResourceCalendars] = "Ignore Resource Calendar"
        },
        Violations = new Dictionary<GanttTaskEnd, string>
        {
            [GanttTaskEnd.Start] = "The start date is before {0} ({1}).",
            [GanttTaskEnd.Finish] = "The finish date is before {0} ({1})."
        },
        ConstraintViolations = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "The start date is before {0} ({1}).",
            [GanttConstraintType.StartNoLaterThan] = "The start date is after {0} ({1}).",
            [GanttConstraintType.FinishNoEarlierThan] = "The finish date is before {0} ({1}).",
            [GanttConstraintType.FinishNoLaterThan] = "The finish date is after {0} ({1}).",
            [GanttConstraintType.MustStartOn] = "The start date isn't {0} ({1}).",
            [GanttConstraintType.MustFinishOn] = "The finish date isn't {0} ({1})."
        },
        LateReasons = new Dictionary<GanttLateReason, string>
        {
            [GanttLateReason.Start] = "Delayed start",
            [GanttLateReason.Progress] = "Behind schedule",
            [GanttLateReason.Finish] = "Delayed finish"
        },
        Commands = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Undo"] = "Undo",
            ["Redo"] = "Redo",
            ["Cut"] = "Cut",
            ["Copy"] = "Copy",
            ["Paste"] = "Paste",
            ["InsertTask"] = "Insert Task",
            ["Delete"] = "Delete",
            ["Indent"] = "Indent",
            ["Outdent"] = "Outdent",
            ["MoveUp"] = "Move Up",
            ["MoveDown"] = "Move Down",
            ["Link"] = "Link Tasks",
            ["Unlink"] = "Unlink Tasks",
            ["SetAuto"] = "Auto Schedule",
            ["SetManual"] = "Manually Schedule",
            ["Expand"] = "Expand",
            ["Collapse"] = "Collapse",
            ["ExpandAll"] = "Expand All",
            ["CollapseAll"] = "Collapse All",
            ["ExpandToLevel"] = "Expand to Level",
            ["TaskInformation"] = "Task Information",
            ["MoveEarlier"] = "Move Earlier",
            ["MoveLater"] = "Move Later",
            ["EndEarlier"] = "Finish Earlier",
            ["EndLater"] = "Finish Later",
            ["ZoomIn"] = "Zoom In",
            ["ZoomOut"] = "Zoom Out",
            ["ResetZoom"] = "Reset Zoom",
            ["ZoomToFit"] = "Entire Project",
            ["ScrollToToday"] = "Scroll to Today",
            ["ScrollToTask"] = "Scroll to Task",
            ["ScrollToStart"] = "Scroll to Start",
            ["ScrollToEnd"] = "Scroll to End",
            ["SelectAll"] = "Select All",
            ["Reschedule"] = "Calculate Project",
            ["EditDependency"] = "Edit Dependency",
            ["HideColumn"] = "Hide Column",
            ["ShowColumn"] = "Show Column",
            ["TaskPath"] = "Task Path",
            ["CriticalPath"] = "Critical Path",
            ["Baseline"] = "Baseline",
            ["SaveBaseline"] = "Set Baseline",
            ["ChangePreview"] = "Preview Changes",
            ["ReapplyFilter"] = "Reapply Filter",
            ["ClearFilter"] = "Clear Filter",
            ["ResourceView"] = "Resource View"
        },
        Modes = new Dictionary<GanttTaskMode, string>
        {
            [GanttTaskMode.Auto] = "Auto Scheduled",
            [GanttTaskMode.Manual] = "Manually Scheduled",
            [GanttTaskMode.AsSoonAsPossible] = "As Soon As Possible"
        },
        ConstraintTypes = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "Start No Earlier Than",
            [GanttConstraintType.StartNoLaterThan] = "Start No Later Than",
            [GanttConstraintType.FinishNoEarlierThan] = "Finish No Earlier Than",
            [GanttConstraintType.FinishNoLaterThan] = "Finish No Later Than",
            [GanttConstraintType.MustStartOn] = "Must Start On",
            [GanttConstraintType.MustFinishOn] = "Must Finish On"
        },
        DependencyTypes = new Dictionary<GanttDependencyType, string>
        {
            [GanttDependencyType.FinishToStart] = "Finish-to-Start (FS)",
            [GanttDependencyType.StartToStart] = "Start-to-Start (SS)",
            [GanttDependencyType.FinishToFinish] = "Finish-to-Finish (FF)",
            [GanttDependencyType.StartToFinish] = "Start-to-Finish (SF)"
        },
        ShowColumnFormat = "Show {0}",
        TodayText = "Today",
        PushedTasksFormat = "Tasks rescheduled: {0}",
        ChangePreviewFormat = "Tasks to be rescheduled: {0}",
        NewViolationsFormat = "New violations: {0}",
        LateFormat = "{0} ({1})",
        BaselineFormat = "Baseline: {0} – {1} (finish variance {2})",
        MissedDeadlineFormat = "{0} (missed by {1})",
        CellInputLabel = "Cell input",
        UnreadCellsFormat = "Cells that couldn't be read: {0}",
        DependencyTitle = "Task Dependency",
        PredecessorLabel = "From",
        SuccessorLabel = "To",
        TypeLabel = "Type",
        LagLabel = "Lag",
        DeleteText = "Delete",
        OkText = "OK",
        CancelText = "Cancel",
        ConfirmText = "Confirm",
        YesText = "Yes",
        NoText = "No",
        TotalRowName = "Project",
        UnassignedRowName = "Unassigned Tasks",
        WorkingDayUnit = "d",
        CalendarDayUnit = "ed",
        WorkingHourUnit = "h",
        WorkingMinuteUnit = "m",
        ListSeparator = ",",
        ListSeparators = [",", ";"],
        DateWithDayFormat = "{1} {0}",
        YearFormat = "{0}",
        YearMonthFormat = "{2} {0}",
        MonthFormat = "{2}",
        QuarterFormat = "Q{3}",
        WeekFormat = "W{4} {5}",
        HourFormat = "{0}",
        MinuteFormat = "{1}",
        DateTimeFormat = "{0} {1}"
    };

    public IReadOnlyDictionary<GanttReasonKind, string> Reasons { get; init; } = ImmutableDictionary<GanttReasonKind, string>.Empty;

    public IReadOnlyDictionary<GanttIssueKind, string> Issues { get; init; } = ImmutableDictionary<GanttIssueKind, string>.Empty;

    public IReadOnlyDictionary<GanttColumnKind, string> Columns { get; init; } = ImmutableDictionary<GanttColumnKind, string>.Empty;

    public IReadOnlyDictionary<GanttTaskEnd, string> Violations { get; init; } = ImmutableDictionary<GanttTaskEnd, string>.Empty;

    public IReadOnlyDictionary<GanttConstraintType, string> ConstraintViolations { get; init; } = ImmutableDictionary<GanttConstraintType, string>.Empty;

    public IReadOnlyDictionary<GanttLateReason, string> LateReasons { get; init; } = ImmutableDictionary<GanttLateReason, string>.Empty;

    public IReadOnlyDictionary<string, string> Commands { get; init; } = ImmutableDictionary<string, string>.Empty;

    public IReadOnlyDictionary<GanttDependencyType, string> DependencyTypes { get; init; } = ImmutableDictionary<GanttDependencyType, string>.Empty;

    public IReadOnlyDictionary<GanttTaskMode, string> Modes { get; init; } = ImmutableDictionary<GanttTaskMode, string>.Empty;

    public IReadOnlyDictionary<GanttConstraintType, string> ConstraintTypes { get; init; } = ImmutableDictionary<GanttConstraintType, string>.Empty;

    public string? UnreadCellsFormat { get; init; }

    public string? TodayText { get; init; }

    public string? PushedTasksFormat { get; init; }

    public string? ChangePreviewFormat { get; init; }

    public string? NewViolationsFormat { get; init; }

    public string? LateFormat { get; init; }

    public string? BaselineFormat { get; init; }

    public string? MissedDeadlineFormat { get; init; }

    public string? CellInputLabel { get; init; }

    public string? ShowColumnFormat { get; init; }

    public string? DependencyTitle { get; init; }

    public string? PredecessorLabel { get; init; }

    public string? SuccessorLabel { get; init; }

    public string? TypeLabel { get; init; }

    public string? LagLabel { get; init; }

    public string? DeleteText { get; init; }

    public string? OkText { get; init; }

    public string? CancelText { get; init; }

    public string? ConfirmText { get; init; }

    public string? YesText { get; init; }

    public string? NoText { get; init; }

    public string? TotalRowName { get; init; }

    public string? UnassignedRowName { get; init; }

    public string? DateWithDayFormat { get; init; }

    public string? YearFormat { get; init; }

    public string? YearMonthFormat { get; init; }

    public string? MonthFormat { get; init; }

    public string? QuarterFormat { get; init; }

    public string? WeekFormat { get; init; }

    public string? HourFormat { get; init; }

    public string? MinuteFormat { get; init; }

    public string? DateTimeFormat { get; init; }

    public string? WorkingDayUnit { get; init; }

    public string? CalendarDayUnit { get; init; }

    public string? WorkingHourUnit { get; init; }

    public string? WorkingMinuteUnit { get; init; }

    public string? ListSeparator { get; init; }

    public IReadOnlyList<string>? ListSeparators { get; init; }

    public IReadOnlyList<string>? DateForms { get; init; }

    public IReadOnlyList<GanttEra>? Eras { get; init; }

    public string? EraFirstYear { get; init; }

    public GanttCharacterMap? Readings { get; init; }

    public GanttCharacterMap? DateReadings { get; init; }
}
