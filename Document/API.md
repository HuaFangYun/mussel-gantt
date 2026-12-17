# MusselGantt API reference

The view component, `AddMusselGantt` and what only the view uses (columns, commands, menus, export, the selection and the event arguments of the view) are in `MusselGantt`. Everything else is in `MusselGantt.Core`, which has no UI and also works on a server.

The behaviour is in the [specification](SPEC.md). Times are `DateTime` (wall-clock times; `Kind` is not used), the days of calendars are `DateOnly`, and lengths are CSS pixels.

## 📋 MusselGanttView

The view component. `Gantt` is required, and other attributes such as `class` and `id` go to the root element. The root gets `data-attached` once its script is attached and placed, and the content is hidden until then.

| Name | Type | Default | Description |
|---|---|---|---|
| `Gantt` | `Gantt` | required | The gantt to show and edit |
| `ReadOnly` | `bool` | `false` | Takes no editing operations and shows no empty row. Selection, copy, filtering, scrolling, zooming and export still work |
| `CommitMode` | `GanttCommitMode` | `Optimistic` | `Optimistic` shows the result without waiting for C#; `Wait` shows it as pending until the answer |
| `ValidationMode` | `GanttValidationMode` | `Stay` | A refused cell with `Wait`: `Stay` keeps the editor open with the reason, `Revert` goes back to the old value and moves. With `Optimistic` both go back to the old value |
| `TaskPermissions` | `Func<GanttTask, GanttTaskPermissions>?` | `null` | What can change on each task: the flags `Dates` (with the task calendar and ignore resource calendars), `Progress`, `Dependencies`, `Other` (name, resources with their units, mode, notes and deadline) and `Constraints` (the constraint type and date), or `All` and `None`. `null` allows everything |
| `TaskCorrector` | `Func<GanttTaskCorrectionContext, GanttTask>?` | `null` | Corrects each task an operation changes directly, before pushes and roll-ups. It gets `Operation`, `Before` (`null` for a new task), `After`, `Snapshot` and `Value` (the `Value` of the drag source for `Drop`), and returns the task to use, made with `with`. A changed `Id` or `ParentId` refuses the operation, and the corrected dates and progress of groups are not used |
| `FillHandleEnabled` | `bool` | `true` | The fill handle at the bottom right of the selected cells |
| `DropEnabled` | `bool` | `true` | Takes a `MusselGanttDragSource` dropped on the timeline as a new task (MusselGanttDragSource) |
| `Layout` | `GanttLayout` | `Both` | `Both`, `Table` or `Timeline` |
| `ViewMode` | `GanttViewMode` | `Tasks` | `Tasks`, or `Resources` for the resource view |
| `Columns` | `IReadOnlyList<GanttColumn>?` | `null` | The table columns in order; `null` uses `GanttColumn.Defaults` |
| `FrozenColumns` | `int` | `1` | How many columns from the start stay while the table scrolls sideways, hidden ones included |
| `TableWidth` | `double?` | `null` | The width of the table beside the timeline; `null` uses the default |
| `Numbering` | `GanttNumbering` | `Row` | `Row` or `Wbs` numbers in the number column and in predecessors |
| `RowHeight` | `int` | `28` | The height of every row of the table and the timeline |
| `ShowColumnLines` | `bool` | `true` | Lines between the table columns |
| `ShowTotalRow` | `bool` | `false` | A read-only total row, numbered 0, at the top |
| `CollapsedIds` | `IReadOnlyCollection<string>?` | `null` | The collapsed groups |
| `CollapsedResourceIds` | `IReadOnlyCollection<string>?` | `null` | The collapsed resource rows of the resource view |
| `TaskFilter` | `Func<GanttTask, bool>?` | `null` | The tasks to show: the ones it returns `true` for, with their ancestors. Applied when another function is passed, by `ReapplyFilter` and on loading, so tasks added or changed after that stay shown |
| `Precision` | `GanttPrecision` | `Day` | `Day` reads, writes, draws and snaps by days, and `Hour` by times, with the tiers of hours and 15 minutes |
| `DurationUnit` | `GanttDurationUnit?` | `null` | The unit of durations shown: `WorkingDays`, `WorkingHours` or `WorkingMinutes`. `null` uses days in the day precision and hours in the hour precision |
| `DayWidth` | `double` | `24` | The width of one day, which is the zoom |
| `MinDayWidth` | `double` | `0.5` | The lower zoom limit |
| `MaxDayWidth` | `double?` | `null` | The upper zoom limit; `null` uses 64, and 3,456 in the hour precision. The width is brought within the limits, and whenever the width used differs from `DayWidth`, `DayWidthChanged` reports it |
| `FirstDayOfWeek` | `DayOfWeek` | `Monday` | The first day of weeks in the time scale and the calendar popup |
| `GridLines` | `GanttGridLines` | `Lower` | Vertical lines of the timeline at the units of the scale: `None`, `Lower`, `Upper` or `Both` |
| `ShowToday` | `bool` | `true` | The line of today |
| `ShowLateTasks` | `bool` | `true` | Diagonal stripes on late tasks, and a "!" with the reason in their progress cells |
| `ShowProgressLine` | `bool` | `false` | The progress line through the progress points of late and ahead tasks |
| `ProgressDate` | `GanttProgressDate` | `StatusDate` | The time progress is judged at: `StatusDate`, or `Today`, which judges at the end of the working time of the day before today. Without the time, neither delays nor the line show |
| `Markers` | `IReadOnlyList<GanttMarker>?` | `null` | Date markers, and periods when `Finish` is set: `Start`, `Finish`, `Text` (the label in the header and its tooltip) and `Color` (a CSS color; `null` uses the CSS variables) |
| `TimeRange` | `GanttTimeRange?` | `null` | `Start` and `End` of the timeline; `null` runs from a year before the first task to a year after the last |
| `ScrollPosition` | `GanttScrollPosition?` | `null` | `Date`, the time at the left of the timeline, and `Top` in pixels, applied when it changes or differs from the position `ScrollPositionChanged` reported |
| `ShowOffscreenIndicators` | `bool` | `true` | A triangle at the edge of the timeline on the rows whose bar is out of view. A click scrolls to the bar |
| `SingleDayBars` | `bool` | `false` | Draws one-day tasks as bars instead of dots |
| `BarLabels` | `GanttBarLabels` | `Progress \| Resources` | The text beside bars: the flags `Progress`, `Resources` and `Name`, or `None` |
| `ShowDependencies` | `bool` | `true` | The dependency lines |
| `ShowTaskPath` | `bool` | `false` | The task path of the active task: the lines of its path colored, and the bars and lines off the path dimmed |
| `ShowCriticalPath` | `bool` | `false` | The critical path: a line under critical bars, critical dependency lines, slack lines behind bars, and the slack in tooltips |
| `CriticalSlackLimit` | `int` | `0` | Tasks with a total slack up to this many working days are critical |
| `MultipleCriticalPaths` | `bool` | `false` | Late dates count from the end of each chain instead of the project finish |
| `Baseline` | `GanttSnapshot?` | `null` | A kept snapshot to compare with: thin bars of its dates over the bars, a line in tooltips, and the baseline and variance columns |
| `ShowBaseline` | `bool` | `true` | Shows the baseline that is passed |
| `ShowChangePreview` | `bool` | `false` | The change preview: a commit of the view that changes the dates of other tasks or adds violations is drawn in place, and waits for Confirm (Enter) or Cancel (Esc) before the before event |
| `TooltipText` | `Func<GanttTask, string?>?` | `null` | Replaces the tooltip of a bar; `null` from the function keeps the built-in text |
| `TaskClass` | `Func<GanttTask, string?>?` | `null` | CSS class names, separated by spaces, for the bar and the table row of a task. The view adds state classes too (Theme) |
| `ColorMode` | `GanttColorMode` | `Group` | `Group`, `Task` or `Resource` |
| `AutoColorLevel` | `int` | `0` | The level of the groups that get automatic colors; 0 is the top level |
| `Palette` | `IReadOnlyList<string>?` | `null` | CSS colors of the automatic colors in order; a color that cannot be read uses the default color at the same position |
| `Culture` | `CultureInfo?` | `null` | Formats of dates and numbers, units and list separators; `null` uses `CultureInfo.CurrentCulture` |
| `TimeProvider` | `TimeProvider?` | `null` | Today; `null` uses `TimeProvider.System` |

### Events

When an app passes a parameter with its `...Changed` event (the `@bind` form) and answers the event with another value, the view shows the value of the app, even when it equals the parameter before.

| Name | Arguments | Description |
|---|---|---|
| `SelectionChanged` | `GanttSelection` | The selection, after the browser or `SelectAsync` changed it |
| `ColumnsChanged` | `IReadOnlyList<GanttColumn>` | A column was resized, hidden or shown by the user |
| `TableWidthChanged` | `double` | The splitter was dragged |
| `CollapsedIdsChanged` | `IReadOnlyCollection<string>` | A group was expanded or collapsed |
| `CollapsedResourceIdsChanged` | `IReadOnlyCollection<string>` | A resource row was expanded or collapsed |
| `ViewModeChanged` | `GanttViewMode` | The `ResourceView` command switched the view |
| `TaskFilterChanged` | `Func<GanttTask, bool>?` | The `ClearFilter` command removed the filter (`null`) |
| `DayWidthChanged` | `double` | The zoom changed |
| `ScrollPositionChanged` | `GanttScrollPosition` | The date at the left or the top changed |
| `ShowTaskPathChanged` | `bool` | The `TaskPath` command turned the task path on or off |
| `ShowCriticalPathChanged` | `bool` | The `CriticalPath` command turned the critical path on or off |
| `ShowBaselineChanged` | `bool` | The `Baseline` command showed or hid the baseline |
| `ShowChangePreviewChanged` | `bool` | The `ChangePreview` command turned the change preview on or off |
| `BaselineSaved` | `GanttSnapshot` | The `SaveBaseline` command handed over the current snapshot to keep as a baseline |
| `ElementClicked`, `ElementDoubleClicked` | `GanttElementPointerEventArgs` | `Kind` (`GanttElementKind`: `Bar`, `Dependency`, `Row` or `Background`), `TaskId`, `Dependency`, `Date` (the time under the pointer: 0:00 of the day in the day precision, the minute in the hour precision), `ShiftKey`, `CtrlKey`, `AltKey` and `MetaKey` |
| `MenuItemClicked` | `GanttMenuItemClickedEventArgs` | `Name` and `Selection`, for the items of `GanttMenuOptions.Items` |
| `TaskChanging`, `TaskChanged` | `GanttTaskChangingEventArgs`, `GanttTaskChangedEventArgs` | `Operation` and `TaskIds`, for dragging bars and the keys that move them. A drag between resources has the change of assignments in `Changes` |
| `TaskReordering`, `TaskReordered` | `GanttTaskReorderingEventArgs`, `GanttTaskReorderedEventArgs` | `TaskIds`, and `ParentId` and `BeforeId` of the place they move to (`null` for the top level and for the end), for dragging rows |
| `CellCommitting`, `CellCommitted` | `GanttCellCommittingEventArgs`, `GanttCellCommittedEventArgs` | `Operation` (`Cell`, or `Fill` for fills) and `Cells` (`GanttCellInput`: `TaskId`, `ColumnId` and `Text`), for cells, pastes, Ctrl+D, Ctrl+Enter and fills |
| `Filling` | `GanttFillingEventArgs` | Before a fill is read: `SourceTaskIds` and `TargetTaskIds` in table order, `AddedRowCount`, `ColumnIds` and `Toggled` (Ctrl or Alt). Setting `Values` gives the texts instead, a list for each target row (the added rows last) with a text for each column (`null` and missing items are skipped). `Cancel` and `Reason` stop the fill |
| `TaskAdding`, `TaskAdded` | `GanttTaskAddingEventArgs`, `GanttTaskAddedEventArgs` | `Operation` (`AddTask` for a task drawn on the empty row, `Drop` for a drag source), `Task` and `Value` (the `Value` of the drag source) |
| `Connecting`, `Connected` | `GanttConnectingEventArgs`, `GanttConnectedEventArgs` | `Dependency` |
| `Reconnecting`, `Reconnected` | `GanttReconnectingEventArgs`, `GanttReconnectedEventArgs` | `OldDependency` and `NewDependency` |
| `DependencyCommitting`, `DependencyCommitted` | `GanttDependencyCommittingEventArgs`, `GanttDependencyCommittedEventArgs` | `OldDependency` and `NewDependency`, for the dependency dialog |
| `Deleting`, `Deleted` | `GanttDeletingEventArgs`, `GanttDeletedEventArgs` | `TaskIds` and `Dependencies`, including what goes along, for delete and cut |
| `Pasting`, `Pasted` | `GanttPastingEventArgs`, `GanttPastedEventArgs` | `Tasks`, for pasting copied tasks |
| `CommitRejected` | `GanttCommitRejectedEventArgs` | `Operation` and `Reason` (`GanttReason`). Not raised when the change preview is canceled |

The arguments of the before events (`…ing`) have `Changes`, the change about to be written (`GanttChangedEventArgs`, with pushed successors and group totals), and `Cancel` and `Reason` (`string?`) to stop it. They arrive after the built-in rules have passed, and after the change preview is confirmed when it shows. The arguments of the after events (`…ed`) have `Changes`, the change that was written.  
`GanttOperation`: `Move`, `Start`, `Finish`, `Progress`, `AddTask`, `Connect`, `Reconnect`, `EditDependency`, `Delete`, `Paste`, `Cell`, `Command`, `Reorder`, `Fill` or `Drop`.

### Members

| Name | Description |
|---|---|
| `Commands` | The command registry of the view (Commands) |
| `Selection` | The current `GanttSelection` |
| `SelectAsync(taskIds)`, `SelectAsync(taskIds, dependencies)`, `ClearSelectionAsync()` | Change the selection |
| `GetLegend()` | `GanttLegendItem` (`Id`, `Name` and `Color`) for each color source of the color mode: the groups with automatic colors and the tasks with their own colors, or the resources |
| `ExportSvgAsync(options, cancellationToken)`, `ExportImageAsync(options, cancellationToken)` | Export |

`GanttSelection` has `TaskIds`, `Dependencies` (`GanttDependencyKey`), `ActiveTaskId`, `ActiveColumnId` and `WholeRows`. `GanttSelection.Empty` selects nothing.

### Columns

`GanttColumn` has `Kind` (`GanttColumnKind`), `Key` (the ID of a `Custom` column, or of a second column of a kind), `Header` (`null` uses the language), `Width` (`100`), `Visible` (`true`), `CanHide` (`true`, a user can hide it) and `Template` (`RenderFragment<GanttTask>?` for `Custom` columns). `Id` is `Key`, or the name of the kind.

| `GanttColumn.Defaults` | Width | Shown |
|---|---|---|
| `Number` | 48 | Always |
| `Name` | 240 | Yes |
| `Duration` | 64 | Yes |
| `Start`, `Finish` | 120 | Yes |
| `Predecessors` | 96 | Yes |
| `Resources` | 120 | Yes |
| `Progress` | 96 | Yes |
| `Mode` | 56 | No |
| `Notes` | 160 | No |
| `Slack` | 64 | No |
| `BaselineStart`, `BaselineFinish` | 120 | No |
| `StartVariance`, `FinishVariance` | 80 | No |
| `Deadline` | 120 | No |
| `Constraint`, `ConstraintDate` | 150, 120 | No |
| `Calendar`, `IgnoreResourceCalendars` | 120, 80 | No |

### Menus

`MusselGanttOptions.Menu` (`GanttMenuOptions`) sets the context menu of every view. `Hidden` lists names of built-in items to leave out: `Cut`, `Copy`, `Paste`, `InsertTask`, `Delete`, `Indent`, `Outdent`, `Link`, `Unlink`, `TaskPath`, `CriticalPath`, `Baseline`, `ChangePreview`, `TaskInformation` and `EditDependency`. `Items` adds items at the end (`GanttMenuItem`: `Name`, `Text` and `Texts`, a text for each culture name), and a click raises `MenuItemClicked`.

## 🖐️ MusselGanttDragSource

Wraps HTML of the app, such as a row of a list, so that it can be dragged to the timeline of a view to add a task. It does not name a view: the view under the pointer takes it. Other attributes such as `class` and `id` go to the root element, which has the class `mussel-gantt-drag-source` and gets `data-attached` once its script is attached.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Value` | `string?` | `null` | Passed to `TaskCorrector`, `TaskAdding` and `TaskAdded`. It is written in the DOM, so pass an ID and look the data up in the handler |
| `Name` | `string?` | `null` | The name of the task, and the text of its preview and the ghost; without it, there is no ghost |
| `Color` | `string?` | `null` | The CSS color of the task and its preview and the ghost (`#` hex, a name, a color function or `var(--…)`); other text is left out |
| `Duration` | `double?` | `null` | The length of the task in `DurationUnit`; `0` makes a milestone. `null`, negative and non-finite values take one working day, or one working hour in the hour precision |
| `DurationUnit` | `GanttDurationUnit?` | `null` | The unit of `Duration`; `null` uses the unit of durations shown by the view |
| `ChildContent` | `RenderFragment?` | `null` | The content to drag from |

The task starts at the unit under the pointer (the day, or the unit of the lower tier in the hour precision), or at the next start of working time, and `Duration` counts working time by the calendar of the task. While Alt is held, the start stays and `Duration` counts calendar days, or elapsed time in the hour precision. In the task view, the task goes after the row above the line between rows, as dragged rows do. In the resource view, it gets the resource of the row at 100% and goes to the end of the top level. The view adds it as it adds a task drawn on the empty row, with the operation `Drop`, and selects its name cell.  
Over a view that takes it, a shadow of the task and the label of its dates show where it goes. Elsewhere, a ghost of one row with `Name` follows the pointer; it has the class `mussel-gantt-drag-ghost` and is added to `body`. When nothing takes the drop, or the drag is cancelled, the ghost returns to the source in 200 ms, or disappears at once with reduced motion or when the source is not shown.  
On touch, the root gets `data-armed` from the long press until the drag ends, for the look of the app.  
While a pen is over it, the root gets `data-pen` and does not pan, so the pen drags it as a mouse does.  

## ⌨️ Commands

`GanttCommandRegistry` is a view's registry of commands.  

| Name | Description |
|---|---|
| `this[name]`, `TryGet(name, out command)`, `All` | The commands |
| `Add(command)`, `Remove(name)` | Commands of the app |
| `SetKeys(name, keys)` | Replaces the keys of a command; an empty list removes them |
| `SetCanExecute(name, canExecute)` | Adds a check to a built-in command; both must allow it |
| `SetExecute(name, execute)` | Replaces what a built-in command does |
| `ExecuteAsync(name, argument)` | Runs a command with the current selection |
| `Changed` | The enabled or checked state of a command changed; also after `Add`, `Remove`, `SetKeys` and `SetExecute` |

`GanttCommand` has `Name`, `DisplayName`, `Keys`, `IsEnabled`, `IsChecked`, `CanExecute`, `GetIsChecked` and `Execute`. The functions receive `GanttCommandContext`: `View`, `Gantt`, `Selection` and `Argument`.  
Keys are written as in MusselDiagram (`Ctrl+Shift+Z`; `Control`, `Meta` and `Cmd` are read as `Ctrl`, and on Mac `Ctrl` matches ⌘).

| `GanttCommands` | Keys | Description |
|---|---|---|
| `Undo`, `Redo` | Ctrl+Z; Ctrl+Y, Ctrl+Shift+Z | Undo and redo |
| `Cut`, `Copy`, `Paste` | Ctrl+X, Ctrl+C, Ctrl+V | Selected tasks |
| `InsertTask` | Insert | A new task before the selected row |
| `Delete` | Delete with rows or a line selected, Ctrl+Delete | Deletes the selected tasks with their descendants, or the selected dependencies |
| `Indent`, `Outdent` | Alt+Shift+Right, Alt+Shift+Left | Indent and outdent. Disabled while the filter hides tasks |
| `MoveUp`, `MoveDown` | Alt+Shift+Up, Alt+Shift+Down | Swaps with the sibling before or after. Disabled while the filter hides tasks |
| `Link`, `Unlink` | Ctrl+F2, Ctrl+Shift+F2 | Links the selected tasks in order. `Unlink` removes every dependency of one selected task, or the dependencies between several |
| `SetAuto`, `SetManual` | Ctrl+Shift+A, Ctrl+Shift+M | Scheduling mode. As soon as possible is chosen in the mode column |
| `Expand`, `Collapse` | Alt+Shift+Plus, Alt+Shift+Minus | The selected groups |
| `ExpandAll`, `CollapseAll`, `ExpandToLevel` | Alt+Shift+`*` on the numeric keypad, none, none | `ExpandToLevel` takes a level from 1 to 9 |
| `TaskInformation` | Shift+F2 | Enabled only when the app sets its execution |
| `MoveEarlier`, `MoveLater` | Alt+Left, Alt+Right | Moves the selected tasks by one working day, or one working hour in the hour precision |
| `EndEarlier`, `EndLater` | none | Moves the finish by the same step |
| `ZoomIn`, `ZoomOut`, `ResetZoom`, `ZoomToFit` | Ctrl+Plus, Ctrl+Minus, Ctrl+0, Ctrl+Shift+H | Zoom |
| `ScrollToToday`, `ScrollToTask`, `ScrollToStart`, `ScrollToEnd` | none | Scrolling |
| `SelectAll` | Ctrl+A | Every shown task |
| `Reschedule` | none | Pushes every task that can move |
| `TaskPath` | none | Turns the task path on and off. Checked while it is on, and in the task menu |
| `CriticalPath` | none | Turns the critical path on and off. Checked while it is on, and in the task menu |
| `Baseline` | none | Shows and hides the baseline. Enabled while a baseline is passed, checked while it is shown, and in the task menu while a baseline is passed |
| `SaveBaseline` | none | Raises `BaselineSaved` with the current snapshot. Disabled in a read-only view |
| `ChangePreview` | none | Turns the change preview on and off. Checked while it is on, in the task menu, and disabled in a read-only view |
| `ReapplyFilter`, `ClearFilter` | Ctrl+F3, F3 | Applies `TaskFilter` again, and removes it. Enabled while a filter is set, and not in the menu |
| `ResourceView` | none | Switches between the task view and the resource view, and raises `ViewModeChanged`. Checked in the resource view, and not in the menu |
| `EditDependency`, `HideColumn`, `ShowColumn` | none | Menu only. `EditDependency` opens the dependency dialog; the column commands take a column ID |

In the resource view, `Indent`, `Outdent`, `MoveUp`, `MoveDown`, `InsertTask`, `Link`, `Unlink`, `EditDependency` and the paste of tasks are disabled, `Expand` and `Collapse` do nothing, and `ExpandAll`, `CollapseAll` and `ExpandToLevel` act on the resource rows.

## 🧱 Gantt

The model. It works without a view. Writing is not thread-safe.  

| Name | Description |
|---|---|
| `new Gantt()` | An empty gantt; set `DataType` and `Options` with `init` |
| `DataType` | `JsonTypeInfo?` of the `Data` of tasks, for JSON |
| `Options` | The `MusselGanttOptions` the gantt and its views follow. If not set, the registered ones once a view shows the gantt, and the built-in languages until then |
| `Snapshot`, `Find(id)` | The current `GanttSnapshot`, and a task of it |
| `Add(task, beforeId)`, `Replace(task)`, `Delete(taskIds)` | Adds a task (as the last child of its parent, or before a sibling), replaces it with a record made by `with`, and deletes tasks with their descendants and dependencies |
| `Move(taskId, parentId, beforeId)`, `Indent(taskId)`, `Outdent(taskId)`, `MoveUp(taskId)`, `MoveDown(taskId)` | The tree |
| `SetStart(taskId, start)`, `SetFinish(taskId, finish)`, `SetDuration(taskId, duration)`, `SetWorkingTime(taskId, workingTime)`, `SetDates(taskId, start, finish)`, `Shift(taskId, workingDays)`, `Shift(taskId, workingTime)`, `SetProgress(taskId, progress)` | Dates and progress, with the pushes that follow. `SetDuration` and `Shift` take working days with fractions (`double`), and the overloads with `TimeSpan` take working time. `SetStart` keeps the duration, and a start in non-working time is not moved |
| `Connect(dependency)`, `Disconnect(predecessorId, successorId)`, `Replace(dependency)`, `SetPredecessors(taskId, dependencies)` | Dependencies |
| `Add(resource, beforeId)`, `Replace(resource)`, `DeleteResources(resourceIds)` | Resources; deleting a resource removes its assignments, and its children go to its nearest remaining ancestor |
| `SetCalendar(calendar)`, `SetCalendars(calendars, projectCalendarId)`, `SetStatusDate(statusDate)` | `SetCalendar` replaces the calendar with the same ID, or adds it, and makes it the project calendar. `SetCalendars` replaces the whole list; the tasks and resources of a removed calendar go back to the project calendar. A list that breaks the rules throws `GanttException`. The status date is a time |
| `RenameTask(id, newId)`, `RenameResource(id, newId)` | Change an ID, with the parents of the children, the ends of dependencies, the assignments and the IDs in the undo history. Not recorded in the history. Throws `GanttException` for an unknown ID, an empty ID or an ID in use, and `InvalidOperationException` inside `BeginUpdate` |
| `Bind(source, lists)` | Binds the lists of an object of the app and returns a `GanttBinding<T>` (Binding). Throws `InvalidOperationException` when already bound or inside `BeginUpdate` |
| `Reschedule()` | Pushes every task that can move |
| `BeginUpdate()` | An `IDisposable` scope; the changes inside become one change when the outermost scope ends |
| `Changed` | `GanttChangedEventArgs` after each change |
| `CanUndo`, `CanRedo`, `Undo()`, `Redo()`, `UndoLimit`, `ClearHistory()` | Undo; `UndoLimit` is 100 by default |
| `Save(stream)`, `SaveAsync(stream)`, `ToJson()` | Writes the current snapshot as JSON |
| `ToJson(snapshot)` | Writes a kept snapshot as JSON, with the `DataType` of this gantt |
| `Load(stream)`, `LoadAsync(stream)`, `LoadJson(json)` | Replaces the contents with JSON, and returns the issues of what was fixed. Throws `GanttException` when the text is not a gantt, or its version is missing, less than 1 or newer, and `InvalidOperationException` while bound |
| `IsModified`, `MarkSaved()` | Whether the contents changed since `MarkSaved` |

Every writing method takes an optional `GanttWriteOptions`: `Tag` (any object, given back in `Changed`) and `History` (`GanttHistoryMode`: `Record`, `Skip` or `Merge`). `BeginUpdate` takes it too, and the outermost scope decides.  
A write that leaves the Gantt as it was (a start held at its constraint date, for example) is no change: there is no `Changed` and no step in the history.  
A write that breaks the model (a duplicate ID, a missing parent or end, a cycle, a milestone with children, a finish before the start, a dependency between a task and its ancestor or descendant, an FF or SF dependency to a group, a lag outside −9,999 to 9,999 days (the same length in hours and minutes), a time outside `DateTime`, a new or changed constraint or calendar on a group, units or maximum units below 0, a resource assigned twice, a missing parent or a cycle of resources) throws `GanttException` and leaves the snapshot as it was. So does a write that moves the fixed end of a task with `MustStartOn` or `MustFinishOn`, or the start of a task that starts as soon as possible with a dependency or a lower constraint to follow.  

`GanttChangedEventArgs`:  

| Name | Description |
|---|---|
| `Before`, `After` | The snapshots |
| `Origin` | `GanttChangeOrigin`: `User`, `Api`, `Undo`, `Redo` or `Load` |
| `Tag` | The tag of the write, or `null` |
| `AddedTasks`, `DeletedTasks`, `UpdatedTasks` | Task IDs; empty with `IsReset` |
| `AddedDependencies`, `DeletedDependencies`, `UpdatedDependencies` | `GanttDependencyKey` values |
| `AddedResources`, `DeletedResources`, `UpdatedResources` | Resource IDs |
| `GetTaskChanges(id)`, `GetDependencyChanges(key)`, `GetResourceChanges(id)` | `GanttChangeParts` flags of an updated item: `Name`, `Dates`, `Progress`, `Mode`, `Kind`, `Parent` (also of a resource), `Order`, `Notes`, `Color`, `Assignments` (with units), `Data`, `Deadline`, `Constraint`, `Type`, `Lag`, `Calendar` (the calendar and ignore resource calendars of a task, the calendar of a resource) and `Units` (the maximum units of a resource) |
| `CalendarChanged`, `StatusDateChanged` | Whether the calendars (or the project calendar) and the status date changed |
| `RenamedTasks`, `RenamedResources` | `GanttIdChange` values (`OldId` and `NewId`) of a rename |
| `IsReset` | Everything changed (loading) |

## 🔌 Binding

`Gantt.Bind(source, lists)` returns `GanttBinding<T>`: `Source`, `Refresh()`, which takes in the changes of objects without notifications, and `Dispose()`, which ends the binding. `lists` is a function that binds the lists of `source` with the methods of `GanttBindingLists<T>`, each with a function that binds the properties of the items with expressions (`x => x.Prop`). The methods return the same object to chain them, and all the lists are read once when the function ends.

| Method | Item binding | Properties |
|---|---|---|
| `Tasks(x => x.List, t => …)` | `GanttTaskBinding<TItem>` | `Id`, `Name`, `Kind`, `Start`, `Finish`, `Deadline`, `Progress`, `Mode`, `Constraint`, `Parent`, `Order`, `Notes`, `Color`, `Calendar` and `IgnoreResourceCalendars`. `Id`, `Start` and `Finish` are required |
| `Dependencies(x => x.List, d => …)` | `GanttDependencyBinding<TItem>` | `Predecessor`, `Successor`, `Type`, `Lag` (`int` or `double`) and `LagUnit`. `Predecessor` and `Successor` are required |
| `Resources(x => x.List, r => …)` | `GanttResourceBinding<TItem>` | `Id`, `Name`, `Color`, `Calendar`, `MaxUnits` and `Parent`. `Id` is required |
| `Assignments(x => x.List, a => …)` | `GanttAssignmentBinding<TItem>` | `Task` and `Resource`, both required, and `Units`. Without `Units`, an assignment keeps the units of the task (100 for a new one) |

- A missing required property and a list bound twice throw `InvalidOperationException`. The lists are `IList<TItem>`. Each item binding has `Create` (`Func<TItem>?`), which makes new items; `null` uses the constructor without parameters
- IDs and their references are `string`, `int`, `long` or `Guid` (`Parent` and `Calendar` are nullable). Dates are `DateOnly` or `DateTime` (`Deadline` is nullable). A `DateOnly` is read with the start or the end of the working time of its day (the date of the current time keeps the time), and written back as the date
- `Constraint(type, date)` binds a `GanttConstraintType?` and a nullable date. An item with only one of them has no constraint, and is not written back until the constraint changes
- `T` and `TItem` carry `DynamicallyAccessedMembers` for trimming and Native AOT

## 📸 GanttSnapshot

An immutable state of the gantt, readable from any thread.  

| Name | Description |
|---|---|
| `Version` | Grows by 1 with each change |
| `Tasks`, `TopLevel` | The tasks in table order, and the top level |
| `Dependencies`, `Resources`, `Calendars`, `Calendar`, `StatusDate` | The rest of the contents. `Calendar` is the project calendar |
| `Start`, `Finish`, `Progress` | The totals of the project; `Start` and `Finish` are `null` without tasks |
| `Find(id)`, `Contains(id)` | A task by ID |
| `GetParent(id)`, `GetChildren(id)`, `HasChildren(id)`, `GetAncestors(id)`, `GetDescendants(id)`, `GetLevel(id)` | The tree; the top level is 0 |
| `GetRowNumber(id)`, `GetWbsNumber(id)`, `FindByRowNumber(number)`, `FindByWbsNumber(number)` | Numbers |
| `GetDuration(id)`, `GetWorkingTime(id)`, `GetStatus(id)` | Working days with fractions (`double`), working time (`TimeSpan`), and `GanttTaskStatus`: `NotStarted`, `InProgress` or `Completed` |
| `FindDependency(predecessorId, successorId)`, `GetPredecessors(id)`, `GetSuccessors(id)` | Dependencies |
| `Violations`, `GetTaskViolations(taskId)` | `GanttViolation` values |
| `GetScheduleStatus(taskId, asOf)`, `GetScheduleStatus(asOf)`, `GetLateTasks(asOf)` | Progress at the time `asOf` as `GanttScheduleStatus`, for a task or a group and for the whole schedule, and the late tasks in table order |
| `GetTaskPath(taskId)` | `GanttTaskPath`: `Predecessors`, `DrivingPredecessors`, `Successors` and `DrivenSuccessors` in table order, `Dependencies` of the path and `DrivingDependencies`, the ones without slack. Empty for an unknown ID |
| `GetCriticalPath(slackLimit, multipleCriticalPaths)` | `GanttCriticalPath`: `Tasks`, the critical tasks and groups in table order, `Dependencies`, the critical ones, `GetSlack(taskId)`, the total slack in working days with fractions (`null` for completed tasks and unknown IDs, the smallest slack of the descendants for groups), and `GetLateFinish(taskId)` (`null` for groups). Deadlines and upper and fixed constraints make the late finish earlier |
| `GetMissedDeadlines()` | The tasks whose finish is after their deadline, in table order |
| `CompareWith(baseline)` | `GanttBaselineComparison`: `GetBaseline(taskId)`, the task as it is in `baseline` (a group with the dates from its children there), and `GetVariance(taskId)`, a `GanttVariance` (`Start`, `Finish` and `Duration`) in working days with fractions, later being positive. The start and the finish count by the calendar of the task now, and the duration is the difference of the durations in the two snapshots. `null` for a task missing from either |
| `FindResource(id)`, `GetAssignedResources(taskId)`, `GetAssignedTasks(resourceId)`, `GetChildResources(id)` | Resources |
| `GetResourceLoad(resourceId, start, end)` | `GanttResourceLoad` over the range: `Work` (the units times the working time of the tasks), `Capacity` (the maximum units times the working time of the resource; a team adds up its members) and `Overallocated` (a day of the range over its capacity; for a team, also a day a member is). The default for an unknown ID or an empty range |
| `FindCalendar(id)` | A calendar by ID |
| `GetColors(mode, autoLevel, paletteSize)`, `GetResourceColors(paletteSize)` | `GanttTaskColor` (`Kind` (`GanttColorKind`: `Color`, `Palette`, `TaskDefault` or `GroupDefault`), `Color` and `Index`) for each task or resource |
| `IsWorkingDay(date)`, `GetDay(date)`, `AddWorkingDays(date, days)`, `CountWorkingDays(from, to)`, `GetNextWorkingDay(date)`, `GetPreviousWorkingDay(date)` | The project calendar, by `DateOnly` |

## 🧩 Elements

All are records, changed with `with`.  

| `GanttTask` | Type | Description |
|---|---|---|
| `Id` | `string` | A new ID by default |
| `Name` | `string` | Empty by default |
| `Kind` | `GanttTaskKind` | `Task` or `Milestone` |
| `Start`, `Finish` | `DateTime` | Required; a group takes them from its descendants. The finish is the time the work ends (17:00 for a day of the default calendar) |
| `Deadline` | `DateTime?` | The time to finish by. It moves nothing, and a group has its own |
| `Constraint` | `GanttConstraint?` | A date the task keeps. A task that becomes a group keeps it, but it does nothing there |
| `Progress` | `int` | 0 to 100 |
| `Mode` | `GanttTaskMode` | `Auto` (pushed), `Manual` or `AsSoonAsPossible` (pushed, and back to the earliest date its dependencies and lower constraints allow) |
| `ParentId` | `string?` | `null` for the top level |
| `Notes`, `Color` | `string?` | A CSS color of the task and its descendants |
| `Assignments` | `ImmutableArray<GanttAssignment>` | The assigned resources in order, with their units |
| `CalendarId` | `string?` | The calendar of the task; `null` uses the project calendar. A group takes none |
| `IgnoreResourceCalendars` | `bool` | Counts by the task calendar alone. A group takes none |
| `Data` | `object?` | App data of the type in `Gantt.DataType`, or `JsonElement` |

| Type | Members |
|---|---|
| `GanttDependency` | `PredecessorId`, `SuccessorId`, `Type` (`GanttDependencyType`: `FinishToStart`, `StartToStart`, `FinishToFinish` or `StartToFinish`), `Lag` and `Key` |
| `GanttAssignment` | `ResourceId` and `Units` (a percentage of 0 or more, `100` by default) |
| `GanttLag` | `Value` (`double`) and `Unit` (`GanttLagUnit`: `WorkingDays`, `CalendarDays`, `WorkingHours` or `WorkingMinutes`) |
| `GanttConstraint` | `Type` (`GanttConstraintType`: `StartNoEarlierThan`, `StartNoLaterThan`, `FinishNoEarlierThan`, `FinishNoLaterThan`, `MustStartOn` or `MustFinishOn`) and `Date` |
| `GanttDependencyKey` | `PredecessorId` and `SuccessorId` |
| `GanttResource` | `Id`, `Name`, `Color`, `CalendarId`, `MaxUnits` (a percentage of 0 or more, `100` by default) and `ParentId` |
| `GanttCalendar` | `Id` (`"standard"` by default), `Name`, `BaseCalendarId`, `WorkingTimes` (8:00 to 12:00 and 13:00 to 17:00 by default), `WeekDays` (Saturday and Sunday without working times by default) and `Days`; `GanttCalendar.Default` |
| `GanttWorkingTime` | `Start` and `End` (`TimeSpan` from 0:00 to 24:00, in whole minutes) |
| `GanttCalendarWeekDay` | `Day` and `WorkingTimes` (empty for a non-working day) |
| `GanttCalendarDay` | `Date`, `Kind` (`GanttDayKind`: `Default`, `NonWorking` or `Working`), `Name`, `Color` and `WorkingTimes` (of a working date; empty uses the default working times) |
| `GanttResourceLoad` | `Work`, `Capacity` and `Overallocated` |

## 🔎 Issues, reasons and violations

`GanttIssue` comes from loading: `Severity` (`GanttIssueSeverity`: `Error` or `Warning`), `Kind` (`GanttIssueKind`: `DuplicateId`, `InvalidParent`, `MilestoneWithChildren`, `MissingDates`, `InvalidFinish`, `InvalidProgress`, `InvalidDependency`, `DuplicateDependency`, `GroupSuccessor`, `Cycle`, `LagOutOfRange`, `InvalidAssignment`, `InvalidCalendar`, `InvalidColor`, `UnreadableData`, `InvalidDeadline`, `InvalidConstraint`, `InvalidResourceParent` or `InvalidUnits`), `Message`, `TaskId`, `Dependency`, `ResourceId` and `Arguments`.  
`GanttReason` comes with a refused commit and an export that is too large: `Kind` (`GanttReasonKind`: `Unreadable`, `OutOfRange`, `MissingTask`, `SelfOrFamily`, `Duplicate`, `Cycle`, `GroupSuccessor`, `FinishBeforeStart`, `Changed`, `Canceled`, `NotAllowed`, `TooLarge`, `App`, `FixedByConstraint` or `FixedByMode`), `Message` and `Arguments`. `App` carries the reason the app gave. `FixedByConstraint` and `FixedByMode` refuse moving a date that a fixed constraint or as soon as possible decides.  
`GanttViolation` is a dependency or a constraint that a task does not keep: `TaskId`, `End` (`GanttTaskEnd`: `Start` or `Finish`), `Required`, the time the dependency or the constraint asks for, and `Dependency` or `Constraint`, the one that is broken (the other is `null`).  
`GanttScheduleStatus` is progress at a time: `State` (`GanttScheduleState`: `OnSchedule`, `Late` or `Ahead`), `ExpectedProgress` (the working days from the start to the time over the duration, rounded down to a whole percent), `Days` (the working days between the progress point and the time, which keep growing after the finish) and `Reason` (`GanttLateReason`: `Start`, `Progress` or `Finish`, only when late).

## 💾 JSON

`Save` and `ToJson` write the following, and `Load` reads it. Times are `yyyy-MM-ddTHH:mm` (with seconds when they have them), dates of calendars `yyyy-MM-dd`, and working times `HH:mm`. Items without a value and default values are not written, and unknown items are ignored.  

| Item | Contents |
|---|---|
| `format` | `"mussel-gantt"` |
| `version` | `4`. Versions 1 to 3, written before 1.2.0, 1.5.0 and 2.0.0, are read too: their dates get the start and the end of the working time of the day, their `calendar` becomes the only calendar, and the `resources` of their tasks become assignments at 100 |
| `tasks` | `id`, `name`, `kind` (`"milestone"`), `start`, `finish`, `deadline`, `progress`, `mode` (`"manual"` or `"asSoonAsPossible"`), `constraint` (`type`, such as `"startNoEarlierThan"` or `"mustFinishOn"`, and `date`), `parent`, `notes`, `color`, `assignments` (`resource`, and `units` when not 100), `calendar`, `ignoreResourceCalendars` (only `true`) and `data`, in table order. Groups have no dates or progress |
| `dependencies` | `predecessor`, `successor`, `type` (`"SS"`, `"FF"` or `"SF"`; FS is not written), `lag` and `unit` (`"ed"`, `"h"` or `"m"`; working days are not written) |
| `resources` | `id`, `name`, `color`, `calendar`, `maxUnits` (when not 100) and `parent` |
| `calendars`, `projectCalendar` | The calendars: `id`, `name`, `base`, `workingTimes` (`start` and `end`, such as `"08:00"` and `"24:00"`), `weekDays` (`day`, an English day name, and `workingTimes`) and `days` (`date`, `kind` (`"nonWorking"` or `"working"`), `name`, `color` and `workingTimes`), and the ID of the project calendar. Not written while the only calendar is the default one |
| `statusDate` | The status date |

## 🖼️ Export

`ExportSvgAsync` and `ExportImageAsync` return a `GanttExportResult`: `Content` (a `Stream` at its start that the app disposes, or `null` when nothing was exported) and `Error` (a `GanttReason` of the kind `TooLarge`). A gantt without tasks returns neither.  
Until JS is attached to the view, and after the view is disposed, both throw `InvalidOperationException`. An export still running when the view is disposed returns a result without `Content` and `Error`.  
Every row that the expansion and the filter show is exported, without the empty row. The resource view exports its rows, with the load cells. Tooltips, classes, styles, the selection and the off-screen indicators are not exported; colors, lines and text formats are written as attributes, so the SVG looks the same without the CSS and in apps such as Word.  

| `GanttSvgExportOptions` | Default | Description |
|---|---|---|
| `IncludeTable` | `true` | The table beside the timeline, with the shown columns. Template columns are blank |
| `Range` | `Tasks` | `GanttExportRange`: `Tasks` (from the day before the first task, baseline or deadline to the end of the bar labels, baselines and deadlines) or `Visible` (the days on the screen) |
| `Background` | `Theme` | `GanttExportBackground`: `Theme` (the background color) or `Transparent` |
| `EmbedFonts` | `false` | Embeds the fonts the page loaded with `@font-face` and the gantt uses |

`GanttImageExportOptions` has the same members except `EmbedFonts` (fonts are always embedded), and also `Format` (`GanttImageFormat`: `Png` or `Jpeg`, `Png` by default), `Scale` (`1`) and `Quality` (`0.92`, JPEG only). A `Scale` that is not a finite number above 0 counts as `1`, and a `Quality` that is not a number from 0 to 1 counts as `0.92`. JPEG always uses the `Theme` background.  

## 🌐 Languages

`MusselGanttOptions.Cultures` maps culture names (case-insensitive) to `GanttTexts`. The empty name (`GanttTexts.English`) and `ja` (`JapaneseTexts.Default`) are built in.  
`services.AddMusselGantt(options => …)` sets what applies to every gantt a view shows and registers the `MusselGanttOptions`. A gantt with its own `Gantt.Options` follows those instead. It is optional; without it the built-in languages apply.  
Each item is looked up from the culture to its parents; a missing or empty item falls back, and English is the last resort. So a language can set only some items, and the built-in texts change with `with`. The formats and units follow `Culture` of the view, and the other texts follow `CultureInfo.CurrentUICulture`.  

```csharp
builder.Services.AddMusselGantt(options => options.Cultures["ja"] = JapaneseTexts.Default with { TotalRowName = "プロジェクト全体" });
```

| `GanttTexts` | Description |
|---|---|
| `Reasons` | The text for each `GanttReasonKind`, filled with its arguments |
| `Issues`, `Violations`, `ConstraintViolations` | Format strings for each `GanttIssueKind`, for each end of a dependency violation, and for each type of a constraint violation (`{0}` the date, `{1}` the name of the type) |
| `LateReasons`, `LateFormat` | The name of each `GanttLateReason`, and the format that adds the working days late to it (`{0} ({1})`) |
| `BaselineFormat`, `MissedDeadlineFormat` | The baseline line of tooltips (`Baseline: {0} – {1} (finish {2})`: the dates and the finish variance), and a missed deadline (`{0} (missed by {1})`: the deadline and the days past it) |
| `Commands`, `Columns`, `DependencyTypes`, `Modes`, `ConstraintTypes` | Display names by command name, by column kind, by dependency type, by mode and by constraint type |
| `TotalRowName`, `UnassignedRowName` | The names of the total row and of the unassigned row of the resource view |
| `WorkingDayUnit`, `CalendarDayUnit`, `WorkingHourUnit`, `WorkingMinuteUnit` | The units of durations and lags, written and read |
| `YesText`, `NoText` | The values of the ignore resource calendars column, written and read |
| `ListSeparator`, `ListSeparators` | The separator written between predecessors and resources, and the ones read |
| `DateForms`, `Eras`, `EraFirstYear`, `Readings`, `DateReadings` | How the table reads dates, in the same shape as the language data of MusselSheet: the forms of a date (`yyyy年M月d日`, `ggge年M月d日` and so on), the eras, the text of an era's first year, and the characters read as others in every value and in dates |
| `DateWithDayFormat`, `YearFormat`, `YearMonthFormat`, `MonthFormat`, `QuarterFormat`, `WeekFormat`, `HourFormat`, `MinuteFormat`, `DateTimeFormat` | Dates in the table and the time scale. `HourFormat` and `MinuteFormat` get the number and its two digits (`{0}`, `{1}`), and `DateTimeFormat` the date with the day of the week and the time (`{0} {1}`) |
| `DependencyTitle`, `PredecessorLabel`, `SuccessorLabel`, `TypeLabel`, `LagLabel`, `DeleteText`, `OkText`, `CancelText` | The dependency dialog |
| `ChangePreviewFormat`, `NewViolationsFormat`, `ConfirmText` | The change preview: the count of tasks that move (`{0} task(s) will move.`), the count of new violations (`{0} new violation(s).`) and the confirm button. The cancel button uses `CancelText` |
| `ShowColumnFormat`, `TodayText`, `UnreadCellsFormat`, `PushedTasksFormat`, `CellInputLabel` | The column menu, the calendar popup, the count of cells a paste could not read, the count of pushed tasks read aloud, and the name of the cell editor |

`GanttEra(Name, ShortName, Initial, Start)` is an era, and `FirstYear` its number for the start year (1 by default). In a form, `ggg`, `gg` and `g` are the name, short name and initial of an era, and `e` and `ee` the year of the era. `EraFirstYear` is the text read as the first year of an era (`元`). `GanttCharacterMap(from, to)` pairs characters by position and takes ranges such as `a-z`; a single character in `to` takes all of `from`.  
`JapaneseTexts` is in `MusselGantt.Languages.Japanese` of `MusselGantt.Core`. A language of your own is written the same way.  

## 🎨 Theme

Link `_content/MusselGantt/MusselGantt.css` in the page head. Colors come from CSS variables, which an app changes from any selector. `mussel-dark` on a container, or on the view itself, switches to the dark values and to dark scrollbars (`color-scheme: dark`), the same class as the other Mussel libraries.  

These are shared with the other Mussel libraries.  

| Variable | Use |
|---|---|
| `--mussel-primary-text`, `--mussel-muted-text` | Text, and the number column and weekday initials |
| `--mussel-grid-line` | Lines of the table and the time scale |
| `--mussel-critical` | Violations |
| `--mussel-font-family` | Font family |

These are for the gantt only. Set them on `.mussel-gantt` or on a `class` given to the view.  

| Variable | Use |
|---|---|
| `--mussel-gantt-background`, `--mussel-gantt-header-background` | The background, and the header of the table and the time scale |
| `--mussel-gantt-text`, `--mussel-gantt-muted-text`, `--mussel-gantt-font` | Text. The view measures the size of `--mussel-gantt-font` for the time scale and exports |
| `--mussel-gantt-line`, `--mussel-gantt-grid-lower`, `--mussel-gantt-grid-upper`, `--mussel-gantt-frozen-line` | Borders, the lines of the lower and upper units of the scale, and the edge of the frozen columns |
| `--mussel-gantt-task-color`, `--mussel-gantt-group-color` | The default colors of tasks and groups |
| `--mussel-gantt-palette-1` … `--mussel-gantt-palette-8` | The automatic colors |
| `--mussel-gantt-rest-mix`, `--mussel-gantt-band-mix` | How much of the task color is in the rest of a bar (35%), and in the background of group rows and periods (12%) |
| `--mussel-gantt-bar-height`, `--mussel-gantt-bar-radius` | The height of bars as a part of the row (0.6), and their corner radius |
| `--mussel-gantt-frame-width`, `--mussel-gantt-frame-dash` | The frame of bars: its width (0, no frame; 1.5 for groups, manual tasks and violations) and its dashes (`none`; `3 2` for manual tasks) |
| `--mussel-gantt-row-background` | The background of table rows. Not set, so rows use the background or the group color |
| `--mussel-gantt-off-day`, `--mussel-gantt-saturday`, `--mussel-gantt-sunday` | Non-working days and hours (also inside the rows of other calendars), and the Saturday and Sunday text of the scale |
| `--mussel-gantt-load`, `--mussel-gantt-overallocation`, `--mussel-gantt-overallocation-text` | The load cells of the resource view (`--mussel-gantt-task-color`), and overallocation: the cells, the marks and the names (`--mussel-gantt-violation`), and the text of its cells (white) |
| `--mussel-gantt-today`, `--mussel-gantt-status` | The lines of today and the status date |
| `--mussel-gantt-marker`, `--mussel-gantt-period`, `--mussel-gantt-period-text` | Date markers and their labels, periods and their labels, and the text of period labels |
| `--mussel-gantt-late`, `--mussel-gantt-progress-line` | The "!" of late tasks, and the progress line (the same color by default) |
| `--mussel-gantt-link`, `--mussel-gantt-link-width`, `--mussel-gantt-violation` | Dependency lines, and violations |
| `--mussel-gantt-path-predecessor`, `--mussel-gantt-path-successor`, `--mussel-gantt-path-dim` | The lines of the task path toward and away from the task, and the opacity of what is off the path (0.3) |
| `--mussel-gantt-critical-path` | The line under critical bars and the critical dependency lines. Slack lines mix it with the background |
| `--mussel-gantt-baseline`, `--mussel-gantt-deadline` | Baseline bars (gray), and deadlines (green; the triangle of a missed one uses `--mussel-gantt-violation`) |
| `--mussel-gantt-constraint` | Constraint marks (gray; a violated one uses `--mussel-gantt-violation`) |
| `--mussel-gantt-selection`, `--mussel-gantt-selection-mix` | The selection, and the moved tasks and cells of the change preview |
| `--mussel-gantt-indicator`, `--mussel-gantt-indicator-size` | The off-screen indicators: their color (`--mussel-gantt-muted-text`) and size (8px) |
| `--mussel-gantt-float-background`, `--mussel-gantt-float-shadow` | Popups, menus, the dialog, reasons and the change preview |

The ghost of a drag source takes `--mussel-gantt-task-color` (when the source has no `Color`), `--mussel-gantt-font` and `--mussel-font-family` from the source, so set them on the source or a container of it, such as one with `mussel-gantt-colors`.  

Classes from `TaskClass` and the state classes are on the bars, their baselines and the table rows. Set on such a class, `--mussel-gantt-baseline` changes the baseline of one task, and `--mussel-gantt-fill`, `--mussel-gantt-rest-mix`, `--mussel-gantt-frame-width`, `--mussel-gantt-frame-dash`, `--mussel-gantt-bar-height` and `--mussel-gantt-bar-radius` change one bar (milestones and one-day circles keep the height of the view), and `--mussel-gantt-text` and `--mussel-gantt-row-background` change one row with its bar label and its cells in exports.

In forced colors (the high contrast of Windows), the view uses the system colors `Canvas`, `CanvasText`, `GrayText`, `Highlight` and `HighlightText` instead of these variables, colors set through classes included.

| Class or attribute | Use |
|---|---|
| `mussel-gantt` | The root of the view |
| `data-attached` | Set on the root when JS is attached. The content is hidden until then |
| `mussel-gantt-colors` | Set by the app on a container, such as a legend, to get the color variables of the gantt outside the view |
| `mussel-gantt-drag-source`, `mussel-gantt-drag-ghost` | The root of a drag source, and its ghost in `body` |
| `mussel-gantt-receiving`, `mussel-gantt-placing` | On the root while a drag source is over the view, and while it is over a place that takes it |
| `mussel-gantt-row`, with `mussel-gantt-group`, `mussel-gantt-total`, `mussel-gantt-new`, `mussel-gantt-selected`, `mussel-gantt-resource` and `mussel-gantt-overallocated` | Table rows: groups, the total row, the empty row, selected rows, and the resource rows of the resource view with overallocated ones |
| `mussel-gantt-cell`, with `mussel-gantt-active`, `mussel-gantt-range`, `mussel-gantt-issue` and `mussel-gantt-late` | Table cells: the active cell, the selected range, dates with violations and missed deadlines, and the progress of late tasks |
| `mussel-gantt-task`, with `mussel-gantt-manual`, `mussel-gantt-bad` and `mussel-gantt-selected` | Bars: manual tasks, violations and selected bars |
| `mussel-gantt-is-complete`, `mussel-gantt-is-in-progress`, `mussel-gantt-is-not-started`, `mussel-gantt-is-late`, `mussel-gantt-is-ahead`, `mussel-gantt-is-critical` | States on bars and table rows: the progress, late or ahead at the date of progress, and critical while the critical path is shown |
| `mussel-gantt-link`, `mussel-gantt-link-bad` | Dependency lines, and lines with violations |
| `mussel-gantt-path-predecessor`, `mussel-gantt-path-successor`, `mussel-gantt-path-slack`, `mussel-gantt-off-path` | Lines of the task path, its lines with slack, and the bars and lines off the path |
| `mussel-gantt-critical-mark`, `mussel-gantt-link-critical`, `mussel-gantt-slack`, `mussel-gantt-slack-end` | The line under critical bars, critical dependency lines, and the slack line and its end |
| `mussel-gantt-baseline` (with `data-id`), `mussel-gantt-deadline` with `mussel-gantt-missed` | The baseline of a task, and the deadline mark in a bar, missed or not |
| `mussel-gantt-constraint`, with `mussel-gantt-constraint-bad` | The constraint mark in a bar, and a violated one |
| `mussel-gantt-previewing`, `mussel-gantt-tentative`, `mussel-gantt-origins`, `mussel-gantt-origin`, `mussel-gantt-indicator-tentative` | The change preview: on the root while it shows, on the bars and cells that change, the layer of the old shapes and each old shape, and the off-screen indicators of moved tasks |
| `mussel-gantt-today`, `mussel-gantt-status` | The lines of today and the status date |
| `mussel-gantt-row-off` | The shading of the non-working time of a row whose calendar differs |
| `mussel-gantt-load`, `mussel-gantt-load-over`, `mussel-gantt-load-text`, `mussel-gantt-over-mark` | The load cells of the resource view, overallocated cells, their text, and the marks of overallocation on collapsed rows |
| `mussel-gantt-marker-line`, `mussel-gantt-marker-flag`, `mussel-gantt-period`, `mussel-gantt-period-flag` | Date markers and their labels, and periods and their labels |
| `mussel-gantt-late`, `mussel-gantt-diamond-late`, `mussel-gantt-late-mark`, `mussel-gantt-progress-line` | The stripes of late bars, circles and milestones, the "!" in progress cells, and the progress line |
| `mussel-gantt-indicator` with `data-side` | An off-screen indicator, with `left` or `right` while it shows |
| `mussel-gantt-reason`, `mussel-gantt-popup`, `mussel-gantt-menu`, `mussel-gantt-dialog`, `mussel-gantt-preview` | Floating parts. The band of the change preview holds `mussel-gantt-preview-text` and `mussel-gantt-preview-buttons` with `mussel-gantt-preview-confirm` and `mussel-gantt-preview-cancel` |

## ⚠️ Limits

| Item | Limit |
|---|---|
| Render mode | Needs an interactive render mode (Server, WebAssembly or Auto). A prerendered view stays hidden until JS is attached |
| Size | The target is 1,000 tasks and 2,000 dependencies with a frame time under 16 ms (95th percentile) while dragging, scrolling and zooming, and 10,000 tasks that load, scroll and edit. With WebAssembly and large schedules or screens, publish with AOT |
| Messages | In Interactive Server, one message from the browser is at most 32 KB by default (`HubOptions.MaximumReceiveMessageSize`). Pasting a large range or selecting many separate tasks needs a larger limit |
| Dates | Times that a calculation would take outside `DateTime` throw `GanttException` |
| Export | Only in a browser, through the view. The image size is limited by the canvas of the browser |
| Fill handle | Adds at most 1,000 rows at once |
| Text | Names, notes and tooltips are plain text |

## 🚧 Not supported yet

As late as possible, scheduling from the finish, durations from work and units, hiding non-working time, screens to edit calendars, sorting and grouping rows, MS Project files (MSPDI), PDF export and printing, and focus on bars and lines.
