namespace MusselGantt;

using System.Collections.Immutable;

public sealed record GanttTexts
{
    public static GanttTexts English { get; } = new()
    {
        Reasons = new Dictionary<GanttReasonKind, string>
        {
            [GanttReasonKind.Unreadable] = "'{0}' cannot be read.",
            [GanttReasonKind.OutOfRange] = "'{0}' is out of range.",
            [GanttReasonKind.MissingTask] = "There is no task {0}.",
            [GanttReasonKind.SelfOrFamily] = "Task {0} is this task, one of its groups or one of its subtasks.",
            [GanttReasonKind.Duplicate] = "There's already a dependency with task {0}.",
            [GanttReasonKind.Cycle] = "The dependency would make a cycle.",
            [GanttReasonKind.GroupSuccessor] = "A group can follow only FS and SS dependencies.",
            [GanttReasonKind.FinishBeforeStart] = "The finish is before the start.",
            [GanttReasonKind.Changed] = "The schedule has changed. Try again.",
            [GanttReasonKind.Canceled] = "The change was canceled.",
            [GanttReasonKind.NotAllowed] = "This change is not allowed for the task.",
            [GanttReasonKind.TooLarge] = "The image is larger than the browser can draw.",
            [GanttReasonKind.FixedByConstraint] = "The constraint fixes this date of the task.",
            [GanttReasonKind.FixedByMode] = "The task starts as soon as possible, so its start cannot be moved."
        },
        Issues = new Dictionary<GanttIssueKind, string>
        {
            [GanttIssueKind.DuplicateId] = "The ID '{0}' is used more than once.",
            [GanttIssueKind.InvalidParent] = "The parent '{1}' of the task '{0}' does not exist or makes a cycle.",
            [GanttIssueKind.MilestoneWithChildren] = "The milestone '{0}' has children, so it became a task.",
            [GanttIssueKind.MissingDates] = "The task '{0}' has no readable dates, so it was left out.",
            [GanttIssueKind.InvalidFinish] = "The finish of the task '{0}' did not fit its start, so it was set to the start.",
            [GanttIssueKind.InvalidProgress] = "The progress of the task '{0}' was not a whole number from 0 to 100.",
            [GanttIssueKind.InvalidDependency] = "The dependency from '{0}' to '{1}' cannot be used.",
            [GanttIssueKind.DuplicateDependency] = "A second dependency between '{0}' and '{1}' was left out.",
            [GanttIssueKind.GroupSuccessor] = "The group '{1}' can follow only FS and SS dependencies, so the dependency from '{0}' was left out.",
            [GanttIssueKind.Cycle] = "The dependency from '{0}' to '{1}' made a cycle, so it was left out.",
            [GanttIssueKind.LagOutOfRange] = "The lag of the dependency from '{0}' to '{1}' was out of range.",
            [GanttIssueKind.InvalidAssignment] = "The resource '{1}' of the task '{0}' does not exist or is assigned twice.",
            [GanttIssueKind.InvalidCalendar] = "The calendar '{0}' is missing or not valid, so it was fixed or the project calendar was used.",
            [GanttIssueKind.InvalidColor] = "The color '{0}' cannot be used, so it was left out.",
            [GanttIssueKind.UnreadableData] = "The data of the task '{0}' cannot be read as the data type.",
            [GanttIssueKind.InvalidDeadline] = "The deadline of the task '{0}' cannot be read, so it was left out.",
            [GanttIssueKind.InvalidConstraint] = "The constraint of the task '{0}' cannot be read, so it was left out.",
            [GanttIssueKind.InvalidResourceParent] = "The parent '{1}' of the resource '{0}' does not exist or makes a cycle, so it was left out.",
            [GanttIssueKind.InvalidUnits] = "The units or max units of the resource '{0}' were not a whole number of 0 or more, so 100% was used."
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
            [GanttTaskEnd.Start] = "The start is before {0} ({1}).",
            [GanttTaskEnd.Finish] = "The finish is before {0} ({1})."
        },
        ConstraintViolations = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "The start is before {0} ({1}).",
            [GanttConstraintType.StartNoLaterThan] = "The start is after {0} ({1}).",
            [GanttConstraintType.FinishNoEarlierThan] = "The finish is before {0} ({1}).",
            [GanttConstraintType.FinishNoLaterThan] = "The finish is after {0} ({1}).",
            [GanttConstraintType.MustStartOn] = "The start is not {0} ({1}).",
            [GanttConstraintType.MustFinishOn] = "The finish is not {0} ({1})."
        },
        LateReasons = new Dictionary<GanttLateReason, string>
        {
            [GanttLateReason.Start] = "Late start",
            [GanttLateReason.Progress] = "Behind schedule",
            [GanttLateReason.Finish] = "Late finish"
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
            ["SaveBaseline"] = "Save Baseline",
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
        PushedTasksFormat = "{0} task(s) moved.",
        ChangePreviewFormat = "{0} task(s) will move.",
        NewViolationsFormat = "{0} new violation(s).",
        LateFormat = "{0} ({1})",
        BaselineFormat = "Baseline: {0} – {1} (finish {2})",
        MissedDeadlineFormat = "{0} (missed by {1})",
        CellInputLabel = "Cell input",
        UnreadCellsFormat = "{0} cell(s) could not be read.",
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
        UnassignedRowName = "Unassigned",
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
