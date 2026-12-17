# MusselGantt specification

The behaviour of the Gantt chart. Parameters, types, theme variables and limits are in [API.md](API.md).

## 📚 Terms

The names of the public API, with the lists of parameters, types and theme variables, are in [API.md](API.md).

| Term | Meaning |
|---|---|
| Gantt (`Gantt`) | The model that holds the tasks, dependencies, resources and calendars. It works without a UI |
| Task (`GanttTask`) | One row of the schedule, with a start, a finish, a duration and progress. It has an ID that is unique in the Gantt |
| Group | A task with child tasks (a summary task in MS Project). Its start, finish and progress are rolled up from its children |
| Milestone | A task drawn as a mark (a diamond). Its kind tells it apart from ordinary tasks. Its duration counts as 0 |
| Dependency (`GanttDependency`) | A rule that links two tasks, a predecessor and a successor. It has a type and a lag |
| Predecessor, successor | The task a dependency comes from is the predecessor, and the task it goes to is the successor |
| Dependency type | FS (the finish of the predecessor to the start of the successor), SS (start to start), FF (finish to finish), SF (start to finish) |
| Lag | The time a dependency puts between the tasks. A negative value is a lead (moving earlier). It has a value and a unit |
| Duration | The working time from the start to the finish, in working days (a part of a day is a fraction of its working time) or in working hours and minutes |
| Calendar (`GanttCalendar`) | The working times of a day, of each day of the week and of dates, with a name and a color for each date. It decides the working days and hours. It can take another calendar as its base |
| Project calendar, task calendar, resource calendar | The calendar of the whole schedule, and the ones a task or a resource points to. A task without one uses the project calendar |
| Working time | The times of a day when work is done, as the calendar decides (8:00 to 12:00 and 13:00 to 17:00 by default) |
| Working day, non-working day | The days with and without working time |
| Automatic task, manual task | An automatic task moves when it is pushed. A task that starts as soon as possible also comes back when its predecessors move earlier. A manual task does not move, and shows as a violation when it does not meet a dependency |
| Push | Moving a successor whose dependency is no longer met until the dependency is met |
| Violation | Dates that do not meet a dependency or a constraint. They happen to manual tasks, tasks with progress, and tasks a constraint holds |
| Constraint | A date rule of a task without children: its start or finish no earlier than, no later than, or on a date (the constraints of MS Project). It wins over dependencies |
| Resource (`GanttResource`) | Who does the work, such as a person, a team or a piece of equipment. It has a name, a color, a calendar, maximum units and a parent |
| Assignment (`GanttAssignment`) | A pairing of a task and a resource, with units (a percentage, 100 by default). A task can have several resources assigned |
| Load | The working time of the tasks assigned to a resource times their units, against its capacity (its maximum units times its working time). Above the capacity the resource is overallocated |
| Progress | % complete (0 to 100). The state (not started, in progress, complete) comes from the % |
| Status date | The time at which progress is checked. The timeline draws a line on it (the status date of MS Project) |
| Progress line | A line from the end of the date of progress through the progress points of late and ahead tasks (the progress line of MS Project) |
| Baseline | A kept snapshot the app passes to the view to compare the schedule with. The view draws the dates each task had in it as a thin bar over the bar (the baseline of MS Project) |
| Variance | How far the current dates are from the baseline, in working days by the current calendar. Later is positive (the variance of MS Project) |
| Deadline | A date a task should finish by. It moves no task but counts in the slack, and a finish after it misses it (the deadline of MS Project) |
| Table | The table of tasks on the left. Values are typed into its cells |
| Timeline | The time axis on the right. It draws the bars, the dependency lines and the shading of non-working days and hours |
| Precision | Day or hour, a parameter of the view. It decides whether the view reads, writes, draws and snaps by days or by times. The values mean the same either way |
| Resource view | The view mode that shows the resources as rows, with the tasks assigned to each under it and its load on the timeline |
| Number column | The leftmost column of the table. It shows row numbers or WBS numbers, and the predecessor column is written with the same numbers |
| View (`MusselGanttView`) | The component that shows and edits the table and the timeline. It can be read-only |
| Filter | A function of the app that tells which tasks the view shows. It changes nothing in the model |
| Commit | Writing the result of an operation to the model, with events before and after |
| Change preview | Stopping a commit to draw what it moves in place, until the user confirms or cancels it |
| Corrector | A function of the app that corrects a task an operation changed, before pushes are computed |
| Fill handle | The small square at the bottom right of the selected cells. Dragging it up or down fills the cells it passes |
| Drag source (`MusselGanttDragSource`) | HTML of the app, such as a row of a list, that can be dragged to the timeline to add a task |
| Binding | Connecting the model to lists of the app's own objects. Changes are written to the objects, and changes of the objects are taken in |
| Snapshot | The state of the model at one time. The model never changes in place: each change makes a new snapshot, and undo makes one with the earlier values |

| Interaction state | Meaning | Entered by |
|---|---|---|
| Idle | No operation | Loading, commit, undo, Esc |
| Pressed | Pressed, but not moved past the threshold. Neither the model nor the display changes | Pressing a bar, a handle, a line, the background or the number of a selected row |
| Dragging | The browser moves a preview: a move, a change of the start, the finish or the progress, a new dependency, a reconnection, moving rows, or the fill handle | Moving past the threshold (the fill handle at once) |
| Awaiting commit | The commit is sent and the view waits for C#. Only with `Wait`; with `Optimistic` the view returns to idle at once | Release |
| Previewing changes | The commit stops, and the view draws what it moves until Enter or Esc. Only with the change preview on | A commit that moves other tasks or adds violations |
| Cell editing | A cell of the table is edited in place | Double-click, F2, typing a character |
| Creating a dependency | In the two-click way of creating, the source end is chosen and the view waits for the target end | A click on a round handle at an end |

Esc or a lost pointer capture during a drag returns to idle without changing the model.

## 📦 Components and packages

| Package | Contents | References |
|---|---|---|
| `MusselGantt.Core` | The Gantt model, scheduling (pushes, parent roll-ups, working time, cycle detection), resource loads, the duration and predecessor formats, undo, binding to app objects, JSON reading and writing, languages. No UI | .NET standard libraries only (dates and numbers are read by the same rules as MusselSheet, kept in the core) |
| `MusselGantt` | The view component, the command registry, JS and CSS | `MusselGantt.Core` (the same version), `Microsoft.AspNetCore.Components.Web` |

With `MusselGantt.Core` alone, a server, a worker or a command-line tool can create, compute and save schedules. Both packages use the namespace `MusselGantt`.

| Component | Role |
|---|---|
| `MusselGanttView` | The view. It puts the table on the left and the timeline on the right, and handles cell editing, dragging bars, creating and editing dependencies, selection, scrolling and zooming |
| `GanttCommandRegistry` | The command registry. Not a visual component. It holds the named operations (adding, deleting and indenting tasks, linking dependencies, undo and so on) and whether each is enabled |
| `MusselGanttDragSource` | Wraps HTML of the app, such as a row of a list, so that a drag from it to the timeline of a view adds a task (Dropping from outside) |

- A view works alone. The app adds tasks and dependencies through the API
- Each view has a command registry. The keys of the view and the toolbar and menus of the app run the same commands. There are no toolbar, menu or property panel components (as in MusselDiagram)
- A `ReadOnly` view takes no editing operations (cell editing, dragging bars, creating and editing dependencies, deleting, drops). Selection, scrolling, zooming and tooltips stay

The view takes its size from its parent element. The splitter between the table and the timeline divides the width between them.

| Item | Content |
|---|---|
| Render modes | Works the same in Interactive Server, WebAssembly and Auto. While prerendering, the view only draws, and it takes operations once JS is attached. What it shows until then follows MusselDiagram |
| Handled in the browser | Pointer and keys, the preview while dragging, snapping to working time, showing the candidates of a new dependency and whether they can be linked, shifting the table columns sideways, the text of a cell being edited (IME) |
| Handled in C# | The model, commits, scheduling, reading input (dates, durations, predecessors), rendering |
| Static assets | Two: the ES module `MusselGantt.js`, with no external libraries, and `MusselGantt.css` |
| Target .NET | net11.0 and net10.0 (as MusselDiagram and MusselSheet). Trimming and Native AOT are supported |

## 🧱 Model

A Gantt (`Gantt`) holds the tasks, dependencies, resources, the calendars with the project calendar, the status date and the current snapshot. All the elements are immutable records, and fields that hold lists (the assignments of a task, and the working times, days of the week and date entries of a calendar) are also compared by their contents for equality.

### Elements

| Element | Holds |
|---|---|
| Task (`GanttTask`) | ID, name, kind (task or milestone), start, finish, deadline, progress, mode (automatic, manual or as soon as possible), constraint, parent, notes, color, assignments (resources with units), calendar, ignore resource calendars, data |
| Dependency (`GanttDependency`) | The IDs of the predecessor and successor tasks, the dependency type, the lag |
| Resource (`GanttResource`) | ID, name, color, calendar, maximum units, parent |
| Calendar (`GanttCalendar`) | ID, name, base calendar, working times, the working times of days of the week, the date entries |

- Task, resource and calendar IDs are non-empty strings, unique among the tasks, among the resources and among the calendars. When the app gives none, the Gantt makes one of 16 random hexadecimal digits. IDs never change
- Dependencies have no ID. They are looked up by the pair of predecessor and successor
- The status date is the time at which progress is checked, and is optional. How its line is drawn is in Timeline
- Durations, row numbers, WBS numbers and states are not stored. They come from the other fields (Queries)

### Tasks

- The start and the finish are times (`DateTime`, a wall-clock time without a time zone; `Kind` is not used). The finish is the time work ends: a one-day task starts at the start of the working time of its day and finishes at its end (8:00 and 17:00 by default), so the date of the finish is its last day. A finish at 0:00 of a calendar that works up to 24:00 shows as the day before (24:00), and so does a milestone at 0:00 with its constraint. Added in 2.0.0 (dates before)
- A task without children always has a start and a finish, and the finish is never before the start. There are no tasks without dates
- The duration is the working time from the start to the finish, by the calendar of the task (Counting working time in Scheduling)
- A milestone starts and finishes at the same time, and its duration is 0. It has no children. Showing a task with a duration as a mark is added later, when needed
- Progress is an integer from 0 to 100 (% complete). The state is not started at 0, in progress from 1 to 99, and complete at 100
- The deadline is a time, and optional. It moves no task, but counts in the late finish (Critical path and slack in Dependency lines). A group has its own, not one from its children. A task whose finish is after its deadline misses it (Drawing bars)
- A task is automatic, manual or as soon as possible, and automatic by default. How each behaves is in Scheduling
- The constraint is a type and a time, and optional (Constraints in Scheduling). A group cannot take one, and a task that becomes a group keeps its constraint, which does nothing while it is a group
- Notes are text that can hold line breaks
- The color is a CSS color string, and is optional. Which color a task is drawn in is in Colors
- Assignments are a list of resource IDs with units, with each resource once. Units are a percentage, an integer of 0 or more (100 by default). They count only in loads and do not change durations or dates (Resource view). Added in 2.0.0
- The calendar is the ID of a calendar, and optional (the project calendar without one). Ignore resource calendars is off by default. A group cannot take a calendar or ignore resource calendars, and a task that becomes a group keeps them, which do nothing while it is a group (Task and resource calendars in Scheduling). Added in 2.0.0

### Hierarchy

- A task has a parent, or is at the top level without one. The Gantt holds the order among siblings, and the row order of the table is a pre-order walk of the tree
- A task with children is a group. The start, finish and progress of a group come from its descendants and cannot be written. How they are computed is in Scheduling
- Automatic or manual is not used while a task is a group
- A group left without children becomes an ordinary task again, with the start, finish and progress last computed
- Deleting a task also deletes its descendants and the dependencies attached to the deleted tasks

### Dependencies

- The predecessor and the successor are two different tasks in the Gantt. Groups can have dependencies too, but only FS and SS can have a group as the successor. How the dependencies of groups work is in Scheduling
- There are no dependencies between an ancestor and its descendant
- There is only one dependency between the same two tasks
- A dependency that makes a cycle cannot be added, and neither can a change of parents that makes one. How cycles are counted is in Scheduling
- The dependency types are FS, SS, FF and SF
- A lag is a value, fractions included, and a unit. The units are working days, calendar days, working hours and working minutes (`d`, `ed`, `h` and `m` in MS Project; hours and minutes added in 2.0.0), and a negative value is a lead. There are no units of weeks, months or a percentage of the predecessor's duration (added later, when needed)

### Resources

- Resources have an order, and a parent (a team) that is optional. The parents have no cycle. Added in 2.0.0
- A resource has a calendar (the project calendar without one) and maximum units, a percentage of 0 or more (100 by default; a team of three people is 300). Added in 2.0.0
- Deleting a resource also removes it from the assignments of the tasks, and its children go to its nearest remaining ancestor

### Calendars

- A Gantt has a list of calendars and the project calendar, one of them. Tasks and resources point to a calendar by ID. Without one, or when the calendar is missing, they use the project calendar (loading warns). Added in 2.0.0 (one calendar before)
- A calendar has working times: ranges within 0:00 to 24:00 in whole minutes, in order without overlaps (8:00 to 12:00 and 13:00 to 17:00 by default). Each day of the week can have its own ranges, and a day of the week with no range is non-working (Saturday and Sunday by default). At least one day of the week works. Work across midnight is written on each day (22:00 to 24:00, and 0:00 to 6:00 of the next day)
- A date has at most one date entry. The entry makes the date non-working (a holiday and so on), working (work on a day off, with its own ranges or the default ones), or leaves it to the day of the week, and it has a name and a color (both optional)
- The working time of a date comes from its date entry when the entry makes it non-working or working, and otherwise from its day of the week
- A calendar can take another calendar as its base, and then holds only what differs: the ranges of days of the week and the date entries. Its default ranges are those of the base. Only a calendar without a base can be a base (one level), and a calendar that is the base of another cannot be deleted
- Deleting a calendar puts the tasks and resources that pointed to it back on the project calendar, in the same change
- The view shows the names and colors of the dates of the project calendar on the timeline and in the calendar popup (Timeline, Table input). It has no screen to make or edit calendars: the app passes them through the API
- What happens to the dates of tasks when a calendar changes is in Scheduling

### Data

- The data of a task (`Data`) is a C# record of the app. The Gantt takes one `JsonTypeInfo<T>` of the data type (source generated)
- Only the type passed, or `JsonElement`, can be written as data, or no data. Anything else throws on writing
- In a Gantt without a data type, data is kept as `JsonElement` and saved as it is
- Data is treated as immutable, lists inside the records included. Changing it after writing also changes what the undo history holds
- Dependencies, resources and calendars have no data

### Snapshots and changes

- `Gantt.Snapshot` is the current snapshot (`GanttSnapshot`). It is immutable and can be read from any thread. Each change makes a new snapshot that shares the unchanged elements with the previous one. Its number (`Version`) grows by 1 with each change
- Only the methods of `Gantt` change a Gantt: add, delete and replace tasks, dependencies and resources, change dates and progress, change parents and the order, rename IDs, and change the calendars and the status date. `Replace` takes an element made with `with`. A binding writes through the same methods (Binding to app objects)
- Writing to a `Gantt` is not thread-safe. A Gantt passed to a view is written from the synchronization context of the view (`InvokeAsync`)
- One call is one change. Dependent changes (pushed successors, the descendants and dependencies of deleted tasks, the assignments and children of deleted resources, the tasks and resources of deleted calendars) are in the same change. The changes inside `BeginUpdate` become one change when the outermost scope ends. A call or a scope that leaves the Gantt as it was (a start held at its constraint date, for example) is no change: there is no new snapshot, no `Gantt.Changed` and no step in the history
- Writing checks the following, and throws without changing the snapshot when one fails
  - IDs are unique
  - Parents, dependency ends, assigned resources and the parents of resources exist
  - The parent trees of tasks and of resources have no cycle. Milestones have no children
  - The finish of a task without children is not before its start. A milestone starts and finishes at the same time
  - The start, finish and progress of a group equal the values computed from its descendants
  - Progress is from 0 to 100. Units and maximum units are 0 or more, and a resource is assigned to a task once
  - A group does not get a new or changed constraint or calendar, or ignore resource calendars (removing them is allowed)
  - Dependencies follow the rules in Dependencies
  - Colors are CSS colors (`#` hex, color names, color functions such as `rgb()`, or `var(--…)`)
  - Calendar IDs are not empty and unique, the project calendar is in the list, a base calendar exists and has no base, each calendar (with its base) has a working day of the week, working times are as in Calendars, and no two date entries of a calendar have the same date
  - Data is of the type passed, or `JsonElement`
- Pushed dates beyond the range of `DateTime`, and the limits of the computation, are in Scheduling

| Event | When | Content |
|---|---|---|
| `Gantt.Changed` | Once after each change, whatever its origin | The snapshots before and after, the origin, the tag, the changed elements (added, deleted and changed tasks, dependencies and resources), what changed (dates, progress, name, kind, automatic or manual, parent and order, notes, color, assignments, data, deadline, constraint, calendar, dependency type and lag, maximum units), and whether the calendars and the status date changed |
| `…ing` of the view | Before a user operation is written | What will be written (the values before and after, pushes and parent roll-ups included). `Cancel` stops it (Commit and validation) |
| `…ed` of the view | After a user operation is written | What was written |

| Origin | Change |
|---|---|
| `User` | An operation of the user in the view |
| `Api` | A method call of the app |
| `Undo`, `Redo` | Undo and redo |
| `Load` | Loading JSON |

The app can pass a tag, any value, when writing, and gets it back in `Changed` to recognize its own writes. Which changes go into the undo history is in Undo.

An exception from a `Changed` handler reaches the caller (a write, undo, redo or load), and the change stays written.

### Queries

Through the methods of a snapshot.

| Question | Content |
|---|---|
| Tree | Parent, children (in order), ancestors, descendants, top-level tasks, and the tasks in table order |
| Numbers | Row numbers (from 1 in table order) and WBS numbers (`1`, `1.2`, `1.2.3`) |
| Dates | Durations in working days (with fractions) and in working time, the start, finish and progress of groups, states, and the start, finish and progress of the whole schedule |
| Dependencies | The predecessors and successors of a task, the dependency between two tasks, violations of dependencies and constraints (Scheduling) |
| Progress by a time | Whether a task, a group or the whole schedule is on schedule, late or ahead at a time, the expected progress, the working days off, the reason of a delay (start, progress or finish), and the late tasks in table order (Timeline) |
| Assignments | The resources assigned to a task, the tasks a resource is assigned to, the children of a resource |
| Loads | The work, the capacity and whether a resource is overallocated over a time range (a team adds up its members). Added in 2.0.0 |
| Calendars | The calendars, a calendar by ID, and by the project calendar: whether a date is a working day, the name and color of a date, the previous and next working days, counting working days (the working days between two dates, a date plus working days) |
| Critical path | The critical tasks and groups, the critical dependencies, and the slack and late finish of each task (Dependency lines. Added in 1.1.0) |
| Deadlines | The tasks whose finish is after their deadline, in table order (Drawing bars. Added in 1.2.0) |
| Baseline | The comparison with a kept snapshot: the task as it was there (a group with the dates from its children there), and the variances of the start and the finish in working days (with fractions) by the calendar of the task now, later being positive, and of the duration (each counted by its own calendar). Empty for a task missing from either. `Gantt.ToJson` also writes a kept snapshot (Drawing bars. Added in 1.2.0) |

### Use without a view

- Without a view, a Gantt can be created, changed, queried, scheduled, and saved to and loaded from JSON
- The model and the scheduling never use today, and their results depend only on the values written. The view gets today from `TimeProvider` (Timeline)
- The selection, the expanded and collapsed groups, the scroll position, the zoom, the widths and visibility of the columns, and the position of the splitter are not in the Gantt. The view holds them
- One Gantt can be passed to several views. There is one undo history per Gantt, and one selection and one set of collapsed groups per view

## 🧮 Scheduling

`MusselGantt.Core` does the scheduling, with the same results without a view.

### Moving tasks

| Task | In scheduling |
|---|---|
| An automatic task without children whose progress is 0 (a moving task) | When it is earlier than the earliest date its dependencies require, it is moved there (a push). When it is later, it stays (gaps are not closed) |
| A task without children that starts as soon as possible, whose progress is 0 (a moving task too) | Always at the earliest date its dependencies and lower bounds (Constraints) require, so it also comes back when they move earlier. Without any of them, it stays. Added in 1.5.0 |
| A manual task | Does not move. When it does not meet a dependency or a constraint, it stays as a violation |
| A task whose progress is above 0 | Does not move, even when automatic. When it does not meet a dependency or a constraint, it stays as a violation |
| A group | Computed from its descendants (Group roll-up) |

- A moving task without dependencies and constraints is not moved by scheduling
- A write that puts a moving task earlier than its dependencies and lower bounds allow (a drag, input, or a write of the app) puts it at the earliest date they allow
- A task changed from manual to automatic or as soon as possible joins the pushing (as soon as possible goes to its earliest date at once). A task changed to manual keeps its dates

### Counting working time

- Working time is counted in the working times of the calendar (Calendars in Model). A duration in working days counts each working day as 1, however long its working time is, and a part of a day as its share of the working time of that day: with the default times, 13:00 to 17:00 of the next day is 0.5 + 1 = 1.5 days. Working hours and minutes count the working time itself. Added in 2.0.0 (whole working days before)
- A time outside the working time is the same point as the end of the working time before it and the start of the one after it (17:00 and 8:00 of the next working day are the same point). Placing a start there counts from the next start of working time, and a finish from the previous end
- A task of n working days finishes n working days after its start. With the default times, 1 day from Monday 8:00 finishes on Monday at 17:00, and 2 days from Monday 13:00 on Wednesday at 12:00
- Moving a task with its duration kept computes the finish again from the new start, to the minute and never before the start. An ordinary task with a duration of 0 (a task in non-working time only) keeps its elapsed time
- In the day precision of the view, a newly entered start is put at the start of the working time of its day and a newly entered finish at its end. Dates that are kept and moved bars keep their time of day (Table input, Dragging bars)

### Dependency rules

A is the finish of the predecessor for FS and FF, and its start for SS and SF. A + lag is A moved by the lag in the working time of the calendar of the successor (Task and resource calendars).

| Type | Ordinary successor | Milestone successor |
|---|---|---|
| FS | Start ≥ A + lag | Time ≥ A + lag |
| SS | Start ≥ A + lag | Time ≥ A + lag |
| FF | Finish ≥ A + lag | Time ≥ A + lag |
| SF | Finish ≥ A + lag | Time ≥ A + lag |

- The finish of a task and the next start of working time are the same point, so an FS successor with no lag starts at the next working time after the finish of its predecessor (Friday 17:00 to Monday 8:00), and the days stay as they were with dates (W(A, 1) then). Added in 2.0.0
- A milestone is a point in time. As a successor, it goes to A + lag, or to the next start of working time when that point is outside the working time
- When the unit of the lag is calendar days, A + lag is the elapsed time of the lag (24 hours a day) after A, put on the working time on the side of the end (the next start for a start, the previous end for a finish)
- A moving task with a lower limit on its finish keeps its duration, and is placed at the earliest start whose finish reaches the limit
- When a group is the predecessor, its start and finish (computed from its descendants) are used
- Only FS and SS can have a group as the successor. A dependency to a group works as a dependency to each of its descendant tasks

### Constraints

| Type | Name | Rule |
|---|---|---|
| Lower bound | `StartNoEarlierThan`, `FinishNoEarlierThan` | The start (the finish) is on the date or later. It is one more lower bound beside the dependencies, and a moving task goes to the later of them |
| Upper bound | `StartNoLaterThan`, `FinishNoLaterThan` | The start (the finish) is on the date or earlier. A push stops at the date, and the dependency that asks for more stays as a violation |
| Fixed | `MustStartOn`, `MustFinishOn` | The start (the finish) is on the date. A push does not move the task, and the dependency stays as a violation |

- A constraint wins over dependencies. Successors further on are pushed from the actual dates. An app that wants to refuse such commits refuses them in the before event
- A write that puts a moving task before a lower bound or after an upper bound (a drag, input, or a write of the app) is held at the date. A write that moves the fixed end of a task with a fixed constraint (a move, changing that end, Alt+← and Alt+→) is refused (`FixedByConstraint`). The other end can be written
- A task that starts as soon as possible refuses writes that move its start while it has a lower bound (a dependency or a lower constraint): a move, the start side, Alt+← and Alt+→, and the start cell (`FixedByMode`). The finish side can be written. To start it later, give it a later `StartNoEarlierThan` or a lag
- Setting or changing a constraint, and adding a task with one, are writes: automatic and as soon as possible tasks move to meet it (a later lower bound moves the task later, and a task after an upper bound comes back). The date of a constraint changes only through the constraint columns and the API
- A constraint time outside the working time counts as the next start of working time for lower bounds and `MustStartOn`, and as the previous end for upper bounds and `MustFinishOn`, by the calendar of the task. Violations are judged against the time as written, and a fixed task on the moved time is not a violation
- Manual tasks and tasks with progress keep their dates and only show constraint violations. A task changed from manual to automatic starts to follow its constraint, as with dependencies
- The constraint of a task that became a group does nothing while it is a group

### Pushing

- Pushing runs when a user operation or a write of the app changes the dates, dependencies, parents, mode, constraints or progress of tasks. The pushed dates are in the same change (Model)
- Undo, redo and loading do not push
- Pushing goes from the changed tasks to their successors in the order of the dependencies (a dependency to a group goes on to its descendants), and does not go on past a task whose dates did not change. In one change, each task is placed again at most once
- A moving task that is earlier than the earliest start that meets all its incoming dependencies (those to its ancestor groups included) and its lower bound is moved there with its duration kept, stopping at an upper bound. A task that starts as soon as possible is moved there also when it is later
- Deleting a task or a dependency places its successors again: tasks that start as soon as possible come back to the bounds that remain, and automatic tasks stay
- Violations unrelated to the current write are not fixed. A method reschedules all the moving tasks, and the app calls it after loading, for example

### Task and resource calendars

- A task counts its working time by its own calendar (the project calendar without one) together with the calendars of its resources: only the time when its calendar works and at least one of its resources works (by the calendar of the resource, or the project calendar for a resource without one). Ignore resource calendars uses the task calendar alone, and so do the times when the two have nothing in common. Added in 2.0.0
- That calendar counts what belongs to the task: its duration, the snapping of its drags, the times of its constraints and deadline, its progress, slack, variances and delays
- A lag counts by the calendar of the successor task, without the calendars of its resources (the project calendar when it has none), and the start it puts is then put on the working time of the successor with its resources. A lag in hours, minutes or calendar days counts the same way
- A group cannot point to a calendar, and its duration and slack count by the project calendar
- A calendar ID that points to no calendar is kept, also when written through the API, and the task or resource counts by the project calendar

### When a calendar changes

- When the working time of an automatic or as soon as possible task changes (a calendar it uses changes, it points to another calendar, ignore resource calendars changes, its resources are replaced or added, or the calendar of one of them changes), its start goes to the working time of the new calendar, and its finish is placed again so that the duration counted with the old calendar in working days stays the same
- Other tasks (manual tasks, milestones, tasks with a duration of 0, and tasks added by the same intake of the binding) keep their dates
- Pushing runs after that. All of it is in the same change as the calendar change

### Group roll-up

- The start is the earliest start of the descendants, and the finish the latest finish. Manual tasks and milestones count too
- Progress is the sum of "working time × progress" over the descendant tasks without children, divided by the sum of their working times and rounded down to an integer. The working times are counted in minutes by the calendar of each task, not in working days. When they add up to 0 (only milestones, for example), it is 100 only when all are 100, and otherwise 0. Changed in 2.3.0 (the weights were working days)
- The progress of the whole schedule uses the same formula over all the tasks without children
- A write that moves a group by n working days (or a working time) moves each of its descendant tasks by n working days (or that working time) by its own calendar, with its duration kept (manual tasks and tasks with progress too). Pushing runs after that

### Cycles

- A dependency of a group counts as a dependency of each of its descendant tasks without children (from any of them for a predecessor group, to any of them for a successor group), whatever its type
- Following the dependencies back to the task they started from is a cycle. Dependencies and changes of parents that make a cycle cannot be written (Model)

### Violations

- A violation is a successor task that does not meet the rules of a dependency, with that dependency. When the successor is a group, each descendant task is checked
- A task without children that does not meet its constraint is a violation too, with that constraint. The required date is the earliest date for a lower bound, the latest for an upper bound, and the date for a fixed one
- Violations happen to manual tasks, tasks with progress, tasks that were loaded and not rescheduled since, and dependencies that an upper or fixed constraint holds back
- Queries give the violating dependencies and tasks, and the dates they require: the violations of dependencies (in dependency order), then those of constraints (in table order), also for one task. How they are shown is in Dependency lines and Table

### Limits

- When a computed time is beyond the range of `DateTime`, the write throws without changing the snapshot
- Lag values are from −9,999 to 9,999 days (the same length in hours and minutes: 239,976 hours), and durations from 0 to 9,999 days

Times, calendars of tasks and resources, and units were added in 2.0.0, and constraints and as soon as possible in 1.5.0 (the critical path and slack in 1.1.0, in Dependency lines, baselines and deadlines in 1.2.0, in Drawing bars, and the preview of pushes in 1.5.0, in Commit and validation). There is no as late as possible, since it would move whenever successors or the project finish move. Scheduling from the finish date and showing what decides a date are added later, when needed.

## 📋 Table

The table of tasks on the left. It is drawn in HTML, and only the visible rows are drawn (Performance). The rows are in table order (a pre-order walk of the tree), and the descendants of collapsed groups and the tasks the filter hides are not shown. The rows of the resource view are in Resource view.

### Columns

| Column | Content |
|---|---|
| Number | The row number or the WBS number |
| Name | The name, indented by level. Groups have an expand and collapse mark, and their names are bold |
| Duration | The duration with the unit text, rounded to 2 decimal places: in working days in the day precision and in working hours in the hour precision, unless `DurationUnit` chooses (days, hours or minutes) |
| Start, finish | The date with the day of the week, and the time in the hour precision (`H:mm`). On the finish side (finish, deadline, finish constraints, baseline finish, and the start, the constraints and the baseline start of a milestone), 0:00 is written as 24:00 of the day before |
| Predecessors | The list of predecessors (in the form `2FS+3d`) |
| Resources | The names of the assigned resources. Units other than 100% follow the name as in MS Project (`Sato [50%]`) |
| Progress | A small bar at the left, and the % at the right (the ! of delays before the %) |
| Automatic or manual | A mark on manual tasks, and another on tasks that start as soon as possible |
| Notes | The first line of the notes |
| Slack | The total slack in working days with the unit text (Critical path and slack in Dependency lines). Empty for completed tasks |
| Baseline start, baseline finish | The dates of the task in the baseline, with the day of the week (Baseline and deadlines in Drawing bars). Empty without a baseline and for tasks added after it |
| Start variance, finish variance | The variances from the baseline in working days with the unit text, with `+` before later dates (`+3d`, `-2d`, `0d`) |
| Deadline | The deadline with the day of the week. A missed deadline is underlined in red, with the text of the tooltip as its tooltip |
| Constraint type, constraint date | The name of the type of the constraint, and its date with the day of the week (Constraints in Scheduling). Empty for groups |
| Task calendar | The name of the calendar of the task (the ID when the name is empty). Empty without one, when the calendar is missing, and for groups. Added in 2.0.0 |
| Ignore resource calendars | Yes or No (Languages). Empty for groups. Added in 2.0.0 |
| App columns | Drawn by the app with a component (`RenderFragment`). Not edited in the table |

- The columns and their order, header texts, widths, whether each is shown, and whether the user can hide it (yes by default) are set by the column list, a parameter of the view. The default list shows number, name, duration, start, finish, predecessors, resources and progress, and hides automatic or manual, notes, slack, the baseline and variance columns, deadline, the constraint columns, task calendar and ignore resource calendars
- The number column is at the left edge. The user cannot hide it, because it is the key to the numbers in the predecessor column
- Texts and formats (unit texts, days of the week, separators) are in Languages. Cell editing is in Table input. The number, slack, baseline and variance columns, and the duration, start, finish and progress of groups, are read-only
- Text is clipped at the cell edge, and clipped text shows in full as the tooltip
- A column is resized by dragging the right edge of its header. When the columns together are wider than the table, they scroll sideways inside the table. A horizontal scroll bar of the table shows below it, and the columns also move with a horizontal wheel over the table (Shift+wheel), a sideways swipe and moving between cells
- A number of columns, set by a parameter of the view, is frozen from the start of the column list, and those columns stay when the table scrolls sideways. Hidden columns count too (with number and name frozen and name hidden, only number stays). The default is 1, the number column only (as Lock first column in MS Project). A count above the number of columns freezes all of them, and frozen columns stay frozen even when they are wider than the table (as `FrozenColumns` in MusselSheet)
- A line is drawn between the frozen columns and the rest, also when the column lines are turned off. The horizontal scroll bar and the sideways shift of the table apply only to the other columns, and moving to a cell hidden under the frozen columns shifts the columns until the cell is visible
- The user hides columns and shows hidden ones from the context menu (Selection, commands and keys). A column shown again goes back to its place in the column list
- There is no screen to reorder columns and no dialog to choose all the columns. To reorder them, the app changes the column list parameter

### Numbers

- A parameter of the view sets the numbering (row numbers or WBS numbers), which the number column and the predecessor column use. The default is row numbers
- Row numbers go from 1 in table order. Expanding and collapsing do not change them, and adding, deleting and moving rows renumber them
- A WBS number joins the places among siblings at each level with `.` (`1`, `1.2`, `1.2.3`). Custom formats (WBS codes) are added later, when needed

### Hierarchy and collapsing

- Pressing the mark of a group expands or collapses it. The rows of the descendants of a collapsed group are not shown. By default all groups are expanded
- Commands expand all, collapse all, and expand down to a given level (Selection, commands and keys)
- The tree follows from the row order and the levels. Indent and outdent change only the level, never the row order. The descendants move along
  - Indent: makes the task the last child of the sibling just above it. Not possible without a sibling above
  - Outdent: puts the task on the level of its parent. The siblings that were below it become its children. Not possible at the top level, nor for a milestone with siblings below it
  - Neither is possible when the two ends of a dependency would become a parent and its child, or when the successor of an FF or SF dependency would become a group (the command is disabled). When it would make a cycle, the reason shows and nothing changes
- Moving up or down swaps the task with the previous or next sibling (with the descendants). Dragging rows moves them too (Dragging rows)

### Filtering

- The `TaskFilter` parameter of the view takes a function that tells whether a task matches. The matching tasks show with all their ancestors, and under a matching group only the matching descendants show. The view has no search box or filter screen: the app builds them and passes the function
- The filter is a state of the view. The data, JSON and undo of the Gantt do not change
- The kept ancestors look like other rows. A matching group with no descendant left has no expand mark. Groups and the total row keep the dates, progress and bars that count their hidden descendants
- Matching is decided only when another function is passed (compared by reference), by the reapply filter command, and when the Gantt loads or another Gantt is passed. The view keeps the tasks hidden at that time, so tasks added or changed afterwards stay shown. The app keeps the function in a field and passes a new one when the conditions change (a lambda written in the markup applies again at every render)
- Filtering does not change collapsing or `CollapsedIds`. A matching task inside a collapsed group shows when the group is expanded
- Reapply filter (Ctrl+F3) decides again with the same function, and clear filter (F3) removes the function and reports `null` with `TaskFilterChanged` (for `@bind-TaskFilter`). Their keys are taken only while the view has the focus and a filter is set. They work in a read-only view, and are not in the context menu
- When another function is passed or the filter is reapplied or cleared, the row of the active task keeps its height in the view, and comes to the nearest edge when it was outside. When the active task is inside a collapsed group or resource, the collapsed row counts. When it is filtered out or there is none, the view goes to the top. The horizontal position does not change
- Dependency lines with an end the filter hides are not drawn and leave the selection. An end inside a collapsed group goes to its nearest visible ancestor as before (Lines in Dependency lines)
- Row numbers and WBS numbers do not change (the numbers skip), and the total row counts all the tasks
- While the filter hides tasks, indent, outdent, move up and move down are disabled, and rows cannot be dragged. Insert, paste and the empty row work, and the added tasks show. Hidden tasks leave the selection, and select all selects the shown tasks. Delete, cut and copy include the hidden descendants of selected groups, and exports have only the shown rows
- Fit all, going to the start and the end of the whole schedule, the range of all the tasks in exports and the time range count all the tasks

### Adding and deleting rows

- Insert adds a new task with the same parent before the selected row
- An empty row shows below the last row. Typing in it adds a new task at the end of the parent of the last shown row
- A new task is automatic, with a duration of 1. Its start is the start of the task in the row above, otherwise in the row below, otherwise today
- Delete deletes the tasks of the selected rows with their descendants (Model). No confirmation dialog opens, and undo brings them back
- A read-only view shows no empty row and takes no adding or deleting. Neither does a view of a Gantt bound to a read-only list of tasks (Binding to app objects)

### Dragging rows

- Dragging the number of a selected row moves all the selected rows (with whole rows selected). Rows apart from each other go together in their order, and a group moves once with its descendants. Over such a number the pointer shows the move shape. Pressing the number of a row that is not selected selects as before, and a selected one released without dragging works as a click. The rows stay selected after the move
- With the mouse and the pen, the drag starts after moving 4 px. On touch, it starts after a long press of 400 ms on a selected row, and moving 8 px before that scrolls. Within 40 px of the top or bottom edge, the rows scroll, on the same conditions as when dragging bars. Esc cancels
- A line between rows shows the drop. The rows go after the row above the line, under the same parent, or become the first children when that row is an expanded group. The left end of the line is at the indentation of the level they go to, and a label shows the count for 2 or more rows. Rows with different parents all become siblings there, in their order. There is no drop onto a row to make children (indent does that)
- Where the rows cannot go (inside a moved group, where a task linked to a moved task would become its ancestor or a cycle would form, inside a group whose "other fields" are turned off), the reason shows beside the pointer while dragging, and releasing there does nothing. Releasing where nothing changes does nothing either
- On release, the move goes to C# once, and is written as one change and one undo step, with the `TaskReordering` and `TaskReordered` events (Commit and validation)
- Rows cannot be dragged in a read-only view, when a moved task or one of its descendants has "other fields" turned off, or while the filter hides tasks

### Rows and the header

- All rows have the same height, set by a parameter of the view (28 pixels by default). The rows of the timeline have the same height. Only the collapsed resource rows of the resource view, which stack their bars, are higher (Resource view)
- A CSS variable (`--mussel-gantt-font`) sets the typeface and the size of the text (12 pixels by default). The row height does not change with the text size
- The header is one row, as high as the header of the timeline (Timeline)
- The table and the timeline are in one container and scroll vertically together. The table stays at the left, and its columns move sideways only inside the table
- The background color of group rows is in Colors
- Vertical lines are drawn between columns. A parameter of the view turns them off (on by default, the same idea as `ShowGridLines` of MusselSheet)
- A parameter of the view shows a total row at the top of the table (off by default). It shows the start, finish, duration and progress of the whole schedule, with the number 0. It is read-only

### Splitter between the table and the timeline

- Dragging the splitter changes the width of the table. Changing the data does not reset the width
- A parameter of the view chooses the layout: the table and the timeline, the table only, or the timeline only

### View state

- The view holds the expanded and collapsed groups, the filter, the widths and visibility of the columns, the width of the table, the layout, the view mode and the collapsed resources (the zoom and the scroll position of the timeline are in Timeline)
- Each can be passed as a parameter, and an event reports when the user changes it. The app can save them per user and restore them
- When the app passes both the parameter and its event and answers with a value other than the one reported, the view shows the value of the app, even when it equals the parameter before. The zoom, the scroll position, and turning the task path, the critical path, the baseline and the change preview on or off work the same. Changed in 2.3.0
- Undo does not record them (Undo)

Sorting and grouping are added later, when needed.

## ⌨️ Table input

Cell editing works as in MusselSheet. The states (ready, input, edit), keys, IME, extending the selection, the clipboard and popups follow the MusselSheet specification, and this chapter has only the differences and the rules of the Gantt.

### Input cells

| Column | Input | Reading |
|---|---|---|
| Name | Text | As typed. Line breaks are removed |
| Duration | A number and a unit | Duration format |
| Start, finish | A date, and in the hour precision a time. ▼ and Alt+Down open a calendar | Date format |
| Predecessors | A list of predecessors | Predecessor format |
| Resources | A list of names, each with units in brackets when not 100% (`Sato [50%]`). ▼ and Alt+Down open a list where several can be checked. The checks in the list follow the typed names, and checking keeps the units written | Split by the list separator (Languages). Each name finds the first resource in the resource order with the same name, in any case and width. An unknown name adds a resource. Units are an integer of 0 or more in `[]` or full-width brackets, and `%` can be left out. A resource written without units keeps its units, and a new one gets 100. A whole text that matches a resource, brackets included (`Team [A]`), is a name. Units that cannot be read reject the cell, and add no resource |
| Progress | A number | An integer from 0 to 100. The trailing `%` can be left out |
| Automatic or manual | ▼ and Alt+Down open a list of automatic, manual and as soon as possible | As a list in MusselSheet |
| Notes | Text with line breaks. Alt+Enter adds a line break | As typed |
| Deadline | A date. ▼ and Alt+Down open a calendar (at the deadline, or at the finish without one). Groups take one too | Date format. Clearing the cell removes the deadline |
| Constraint type | ▼ and Alt+Down open a list. Groups take none | The name of the language or of English, or the abbreviation (`SNET`, `SNLT`, `FNET`, `FNLT`, `MSO`, `MFO`), in any case. A new type puts the date at the current start (start constraints) or finish (finish constraints), so the task does not move. The same type keeps the date. Clearing the cell removes the constraint with its date |
| Constraint date | A date. ▼ and Alt+Down open a calendar. Only rows with a type take one | Date format. Committing it empty does nothing |
| Task calendar | A name. ▼ and Alt+Down open the list of calendar names. Groups take none | The name of a calendar, in any case and width. An unknown name is rejected. Clearing the cell removes the calendar |
| Ignore resource calendars | Yes or No. ▼ and Alt+Down open the list. Groups take none | Yes or No of the language or of English. Committing it empty does nothing |

- The number, slack, baseline and variance columns, and the duration, start, finish and progress of groups, are input-disabled (they can still be selected and copied)
- The task calendar and ignore resource calendars need the permission of dates (`Dates` of `TaskPermissions`), since they move the dates of automatic tasks
- The text of durations, dates, predecessors and progress is read after full-width ASCII becomes half-width, as in MusselSheet
- Input into a cell of the empty last row adds a new task, then writes the value (Table)
- The edit text (the text when editing starts, and the copied text) is the short form without the day of the week for dates (with a four-digit year; when the short date of the culture has more than digits, `/`, `.` and `-`, the fields in the order of the culture with `/`, as in MusselSheet), the number without `%` for progress, and the name for automatic or manual (the cell of the table shows only the marks). The others are the same as shown
- The calendar shows the non-working days and the names and colors of dates
- Starting edit with F2 or a double-click shows no calendar that follows the typed date. The calendar opens with ▼ and Alt+Down (instead of the calendar in edit of MusselSheet)
- Delete with cells selected clears the values of the columns that can be empty (name, predecessors, resources, notes, deadline, the constraint type with its date, and task calendar), and does nothing in the other columns. Delete with rows selected deletes the tasks (Selection, commands and keys)
- A paste, fill, clear or copy of a range of cells, and a command or menu item on a range chosen with Shift, use the rows shown when they were asked for: when the rows have changed by the time they run (a group collapsed just before, for example), they are refused as changed and write or copy nothing

### Date format

- Dates are read by the same rules as MusselSheet (`2026/11/5`, `11/5`, `1105`, `2026年11月5日`, `令和8年11月5日`, `R8.11.5` and so on). Forms without a day, such as `11月`, are not read
- A day of the week before or after the date (in the shown form, such as `(木)` or `Thu`) is removed before reading
- A date without a year takes the year that puts it nearest the current date of the cell (the finish for an empty deadline, and today in the empty row)
- Ctrl+; enters today. The view gets today from its `TimeProvider`
- In the day precision, a newly entered date goes to the start of the working time of its day for the start and start constraints, and to the end for the finish, a milestone, the deadline and finish constraints, by the calendar of the task. The date shown in the cell keeps its time
- In the hour precision, a time (`H:mm`) follows the date after a space. `24:00` is read only on the finish side, as the end of that day. A time alone takes the date of the cell (today in the empty row), and a date alone is placed as in the day precision. Choosing a day in the calendar popup keeps the time of the cell. Added in 2.0.0

### Duration format

- A number and a unit: `d` (working days), `h` (working hours), `m` (working minutes) or the unit texts of the language (Languages). Without a unit, the unit shown is used. Fractions are read (`0.5d`, `1.5h`). From 0 to 9,999 days (the same length in hours and minutes). Hours and minutes added in 2.0.0
- Hours and minutes become working time rounded to the minute. Days are counted by the working time of each day (Counting working time in Scheduling)
- Entering 0 makes the task a milestone, with the finish at the start. Entering more than 0 on a milestone makes it an ordinary task again
- Durations in weeks, months, calendar days (`ed`) or elapsed time, and estimated durations (`?`), are not read

### Predecessor format

- `<number><type><lag>` items joined by the list separator. Examples: `2`, `3SS`, `5FS+2d`, `1.2FF-1d`, `4FS+1h`
- The number is of the same kind as in the number column (row number or WBS number)
- The type is FS, SS, FF or SF, in any case, and FS when left out
- The lag is `+` or `-`, a number and a unit (`d`, `ed`, `h`, `m` or the unit texts of the language). Fractions are read. Without a unit it is in working days, and without a lag it is 0
- The list entered becomes all the predecessors of the task. Adding, deleting and changing them is one change
- The list shows only the number for FS with a lag of 0. Otherwise it adds the type, and the lag when the lag is not 0 (`3SS`, `5FS+2d`). The list is in table order
- The input is rejected when no task has the number, when it is the task itself, an ancestor or a descendant, when a number appears twice, when it would make a cycle, when it is FF or SF with a group as the successor, and when the lag is out of range

### Start, finish and duration

| Cell entered | Kept | Computed again |
|---|---|---|
| Start | Duration | Finish |
| Finish | Start | Duration. A finish before the start is rejected |
| Duration | Start | Finish |

- Entering the start or the finish of a milestone puts both at that time
- In the hour precision, a finish before the start is rejected by its time. In the day precision, a finish on a date before the start date is rejected
- Pushing runs after the write. A moving task put earlier than its dependencies allow goes to the earliest date they allow (Scheduling)

### Movement

- Enter moves down, and Tab to the right. Tab in the last input cell of a row goes to the first input cell of the next row
- Enter and Tab skip input-disabled cells. After Tab moved right, Enter goes below the column where the Tabs started
- Enter and Tab in the last row go to the empty row
- Ctrl+arrows go to the edge of the table. Down goes to the row of the last task and does not stop on the empty row (instead of the data edge of MusselSheet)
- Other moves are as in MusselSheet (as with `Down`, `NextRow`, `EnterAndTab` and `TabReturnEnabled` of MusselSheet)

### Paste and fill

- Paste puts text split by tabs and line breaks from the top left of the selection, as in MusselSheet. Input-disabled cells are skipped
- Rows beyond the last row go into new tasks, added under the parent of the last row. Columns beyond the right edge are dropped
- In one row, the start, finish and duration are applied in that order (the duration wins last), and then the constraint type and its date
- Cells that cannot be read are skipped, and a message gives the count
- Ctrl+D copies the edit text of the first row to the other rows (as in MusselSheet). Ctrl+Enter fills the selected cells with the typed text
- There is no Ctrl+R
- A paste, Ctrl+D and Ctrl+Enter are each one change, pushes included

### Fill handle

- While cells are selected and nothing is being edited, a small square shows at the bottom right of the selection (as in MusselSheet). Dragging it up or down shows the frame of the cells to fill, and the release fills them. It moves only up and down, so a fill never crosses columns of different kinds. Dropping inside the selection does nothing, Esc cancels, and the table scrolls near its top and bottom edges (40 px) on the same conditions as when dragging bars. Added in 1.4.0
- Ctrl or Alt at the release swaps copying and the series, in the columns that have a series. With touch the handle has a larger target and can be dragged at once, and there is no swap
- Only the rows shown are filled. Cells that cannot be typed into (the dates and progress of groups, for example) are skipped, and values that cannot be read are skipped and counted, as with a paste. In a row, the start, the finish and the duration are applied in that order
- Dragging below the last row adds tasks. While dragging, the extra rows show as empty rows in the frame, and the release adds that many tasks at the end, under the parent of the last row, and fills them (`Step 3` → `Step 4` …). At most 1,000 rows are added at once. A read-only view and a Gantt bound to a read-only list of tasks stop at the last row
- Columns without a value from the fill get the values of a new task (Adding and deleting rows)

| Column | One cell | Several cells | Ctrl or Alt |
|---|---|---|---|
| Name, notes | The last number in the text goes up by 1, keeping its digits (`Step 1` → `Step 2`, `Step 01` → `Step 02`). Text without a number repeats | With the same text around the numbers, their step (or the least-squares line). Otherwise the cells repeat, and each number goes up by 1 per round | Copy |
| Duration, progress | Copy | Their step (or the least-squares line), rounded to 2 decimal places for durations (in the unit shown) and to whole numbers for progress. Values out of range (a duration of 0 to 9,999 days, progress of 0 to 100) are skipped | +1 for one cell, copy for several |
| Start, finish, deadline, constraint date | +1 working day | Their step in working days (or the least-squares line). By months when the cells are on the same day of the month and the months step evenly. Rows without a constraint type are skipped. In the hour precision the dates step and the times of the cells repeat | Copy |
| Predecessors | By rows: a predecessor one row up points one row up from each row, keeping its type and lag, in the numbers of the number column. Several rows repeat their pattern. Rows outside the table, the row itself and its ancestors are skipped, and a row without predecessors clears them | Same | Copy |
| Resources, mode, constraint type, task calendar, ignore resource calendars | Repeat | Repeat | — |

- `Filling` comes first, with the source tasks, the target tasks, the number of added rows, the columns and whether Ctrl or Alt was held. It can give the values instead (the names of weekdays, for example) or cancel. Then the fill runs as a cell commit: reading, the corrector, pushes and roll-ups, `CellCommitting` with the operation `Fill`, writing, and `CellCommitted` (Commit and validation)
- The filled values and the added rows show with the rendering of C#, as with a paste. A fill is one undo step
- `FillHandleEnabled` turns the handle off. There is no double-click on the handle: the rule of MusselSheet that stops at the rows with values does not work when every row has values

### Commit and rejection

- Text is read in C#. How a commit waits follows `CommitMode` of the view (Commit and validation)
- `ValidationMode` decides what a rejected cell does (`Stay` by default)

| `ValidationMode` | `Wait` | `Optimistic` |
|---|---|---|
| `Stay` | Stays on the cell with the reason, until fixed or Esc | Goes back to the old value and shows the reason |
| `Revert` | Goes back to the old value, moves, and shows the reason | Goes back to the old value and shows the reason |

- The reason shows below the active cell until the next key, move or IME input
- Text that cannot be stored as a typed value is not stored, so there is no `AcceptAndMark` of MusselSheet

### Violation marks

- The start or finish cell of a task with a violation of a dependency or a constraint (the one that breaks the rule) gets a red underline, with the reason as the tooltip (Violations in Scheduling)

### Delay marks

- The progress cell of a late task gets a "!" before the %, with the reason and the working days late as the tooltip, for example "Behind schedule (4.2d)" (Today and the status date in Timeline)
- When the progress column is hidden, the name cell carries the same text as its description

### Task information

- There is no dialog to edit all the fields of a task. Shift+F2 runs the "Task information" command, and the app opens its own dialog (Selection, commands and keys)

Marks on changed cells, and showing typed values on the bars at every keystroke, are added later, when needed.

## 🕒 Timeline

The time axis on the right. It is one SVG, and only the visible time range and the visible rows are drawn (Performance).

### Zoom and header tiers

- The zoom is the width of one day in pixels. The default is 24, and parameters of the view change the limits (0.5 to 64 by default, and 0.5 to 3,456 in the hour precision, where 15 minutes are 36 pixels). The zoom is brought within the limits, and whenever the width used differs from the width given, the width used is reported. When a change of the precision or the limits changes the width, the date at the left edge stays
- The header has two tiers, whose units depend on the width of a day

| Width of a day | Upper tier | Lower tier |
|---|---|---|
| 20 or more | Year and month | Day (the date and the day of the week in one letter) |
| 6 to under 20 | Year and month | Week (the week number and the first day of the week) |
| 1.5 to under 6 | Year | Month |
| Under 1.5 | Year | Quarter |

In the hour precision, two more levels come above them. Added in 2.0.0

| Width of a day | Upper tier | Lower tier |
|---|---|---|
| 2,304 or more | The day of the week, the date and the hour (`Mon 11/2 9:00`) | 15 minutes (the minutes in two digits) |
| 576 to under 2,304 | The day of the week and the date (`Mon 11/2`) | Hour (the number of the hour) |

- The widths in the table are for text of 12 pixels. The view measures its text size and scales the widths where the tiers change by the same ratio (26.7 or more for the day tier at 16 pixels). Whether the text of the week tier fits, and the widths of texts in exports, also use the measured size
- A parameter of the view sets the first day of the week (Monday by default). Week numbers follow ISO 8601 when weeks start on Monday, and otherwise the week that contains January 1 is week 1
- The formats of the header texts are in Languages. The app can pass a format per unit to change them. Fiscal years are added later, when needed
- Both tiers are as high as a row
- The day tier shows the day of the week in one letter under the date, at 10/12 of the text size. The week tier shows only the first day of the week when the text does not fit the width of the week
- A parameter of the view chooses the vertical grid lines: none, at the borders of the lower tier units, at the borders of the upper tier units, or both (the lower tier by default). The lines of the upper tier are drawn with a CSS variable of a darker color. Horizontal lines are drawn at the borders of rows

### Zooming

- Ctrl+wheel, Alt+wheel and pinch zoom, keeping the time under the pointer still. Meanwhile, what is drawn stretches and shrinks sideways, and only the text is scaled by the inverse ratio to keep its shape. A header tier whose current unit drops below its minimum width while zooming out is hidden. The timeline is drawn again when zooming stops
- The commands are zoom in, zoom out, the default zoom, and fit all (the zoom at which all the tasks fit in the visible width; in the hour precision with a twentieth of their length, at least an hour, on each side, and today without tasks). Zooming in and out keeps the time at the left edge of the timeline (the keys are in Selection, commands and keys)
- The width of a day is a state of the view. It can be passed as a parameter, and an event reports when it changes (View state in Table)

### Scrolling

- The wheel scrolls vertically, moving the table and the timeline together. Shift+wheel scrolls sideways (time over the timeline, columns over the table)
- The horizontal scroll bar for time is at the bottom edge of the view, across the full width (under the table too). The scroll bar for the table columns shows only when the columns are wider than the table, under the table and above the time scroll bar
- On touch, one finger scrolls (operations on bars are in Dragging bars). A sideways swipe over the table moves the table columns, without inertia
- Commands go to today, to the selected task (the collapsed row it is inside when its row is not shown), and to the start and the end of the whole schedule, leaving 2 days (2 hours in the hour precision) before them
- The time at the left edge and the vertical position are states of the view. They can be passed as parameters, and an event reports when they change. By default the view starts 2 days before the start of all the tasks (2 days before today without tasks), at the top. In the hour precision, it starts 2 hours before the start of all the tasks

### Off-screen indicators

- On a row whose bar is wholly outside the visible part of the timeline, a small triangle shows in the middle of the row at that edge (◀ at the left, ▶ at the right), with the tooltip of the bar on hover. It is the same for tasks, milestones, groups and the total row, and does not show for bars outside the time range
- A click or a tap scrolls to the bar as going to the selected task does (its start 2 days, or 2 hours in the hour precision, from the left edge), without changing the selection and without a click event. A long press on touch does the same, and dragging from it pans. It takes no focus; from the keyboard, going to the selected task does the same
- It hides while a bar is dragged, a task is drawn on the empty row, a dependency is created or reconnected, and while zooming, and it is not exported. It shows in a read-only view
- The `ShowOffscreenIndicators` parameter turns it off (on by default). Its color and size are CSS variables (Colors), and its hit area is wider on touch

### Time range

- By default the range is from the start to the finish of all the tasks (today without tasks), plus one year before and one year after. The range follows the tasks, and when it grows to the left, the visible days stay where they are
- When a parameter of the view sets the range, only that range is drawn. Bars reaching outside it are cut at its edges
- The range does not change during a drag (Dragging bars)

### Non-working days and hours

- The columns of the non-working days of the project calendar are shaded behind the bars. Below 4 pixels per day, the shading is not drawn
- In the hour precision, the non-working hours of the project calendar are shaded too, from 48 pixels per day. Added in 2.0.0
- The shading color is the color of the date entry when it has one, otherwise a CSS variable (Colors)
- A row whose task calendar (with its resources, Scheduling) has less working time than the project calendar gets the difference shaded inside the row only: the hours too where the hours of the timeline are shaded, otherwise the non-working days only. Where the task works more, the shading of the whole timeline stays. Group rows get none. Added in 2.0.0
- In the day tier of the header, Saturdays, Sundays and non-working days of the project calendar have their own text colors (non-working days the same as Sundays), and the names of dates show as tooltips

### Today and the status date

- The today line is drawn vertically through the middle of the column of today, and again when the date changes. In the hour precision it is at the current time, drawn again each minute. The view gets today from its `TimeProvider`. A parameter of the view turns it off (on by default)
- The status date line is drawn at the right edge of the column of the day of the status date (the end of that day), and in the hour precision at its time, with a label in the header (the status date). Without a status date, neither shows
- Progress is judged at the time of progress: the status date by default, or the end of the working time of the day before today when the `ProgressDate` parameter of the view is `Today` (today has not ended). Without that time, no delay shows
- A task is late when its progress is below the expected progress: the working days from its start to that time over its duration (by the calendar of the task), rounded down to a whole percent. A milestone, or a task of no working days, expects 100 once its finish is on or before the date. A delay has one reason: the finish (its finish has passed), the start (0% after its start), or the progress. Groups and the total row are judged by their rolled-up dates and progress
- Late tasks get diagonal stripes in their own color from their progress point to that date (to their finish when it comes first). Milestones are striped whole, and circles over their late part. The `ShowLateTasks` parameter turns the stripes and the delay marks of the table off (on by default)
- The progress line runs down from the end of that date, bends to the progress point of every late or ahead row (left for delays, right for tasks ahead, as in MS Project), and goes straight past the rows on schedule, over the rows drawn. The `ShowProgressLine` parameter shows it (off by default)
- The colors of the lines are in Colors

### Markers and periods

- The `Markers` parameter of the view takes a list of `GanttMarker`. One without `Finish` is a date marker, and one with `Finish` is a period from `Start` to `Finish`. They are not data of the Gantt (not saved, not undone), so the app passes its own sprints, freezes, release decisions and events as they are
- A date marker is a dashed vertical line through the middle of the column of its date. A period is a light fill from the start of its first day to the end of its last day. Both are drawn behind the dependency lines and the bars, over the shading of non-working days
- The text shows in the upper tier of the header, where the status date label is. A date marker gets a label in its color with white text at the right of its line (up to 160 pixels wide for text of 12 pixels, scaled with the text size), and a period a light label across its width with text in its color. Text that does not fit is cut, and the whole text shows as a tooltip. Later markers lie over earlier ones, and the status date label over all of them. A marker without text has no label
- `Color` is the color of one marker (CSS color syntax, as for tasks; other values are ignored). The default colors are CSS variables (Colors)
- A period whose finish is before its start is not drawn. Markers take no clicks

Custom time units are added later, when needed.

## 🟦 Drawing bars

Tasks are drawn in the rows of the timeline. In the day precision, every shape lies from the left edge of the start date to the right edge of the finish date (the finish date included), so the times round to whole days. In the hour precision, every shape lies from the start time to the finish time, and a milestone is at its time.

### Shapes

| Task | Shape |
|---|---|
| Ordinary task | A bar in the vertical middle of the row |
| One-day task (an ordinary task that starts and finishes on the same date; in the hour precision, at the same time) | A circle. A parameter of the view can make it a bar |
| Milestone | A diamond in the middle of the column of its date (the date shown in the table) |
| Group | A bar of the same shape as an ordinary one, with a frame |
| Total row (Table) | The same as a group |

- CSS variables set the bar height (a ratio of the row height) and the corner radius (0.6 and 0 by default). Circles and diamonds follow the bar height of the whole view
- Manual tasks get a dashed frame
- Tasks with a violation get a red frame (Violations in Scheduling)
- The colors are in Colors

### Progress

- The completed part is filled from the left, and the rest with a light tint of the same color (how the colors are made is in Colors)
- The right end of the completed part is "duration × progress ÷ 100" working days from the start, by the calendar of the task. Non-working time is passed over without counting, and in the day precision a fraction fills that share of the width of its day. An ordinary task with a duration of 0 is filled by a ratio of its width
- A circle is filled from the left by the same ratio. A milestone is filled at progress 100, and otherwise has only its frame
- The progress of a group is the value computed from its descendants (Scheduling)

### Bar labels

- To the right of the bar come the progress (✓ for 100, otherwise the %) and the names of the resources, with units other than 100% as in the table (`Sato [50%]`). A parameter of the view chooses the items shown (progress, resources, name)
- No text is written inside bars
- The text color is a CSS variable, the shared `--mussel-primary-text` by default

### Selection and hover

- A selected bar gets a frame in the selection color. The handles (ends, progress, dependencies) are in Dragging bars and Dependency lines
- On hover, the pointer shape follows the grab area under it (Dragging bars)

### Baseline and deadlines

- The `Baseline` parameter of the view takes a kept snapshot (`GanttSnapshot`) to compare with, and the view compares the tasks by ID. Snapshots are immutable, so the app keeps the snapshot of the time, or loads saved JSON and passes its snapshot. How many to keep and which to pass is up to the app, and the data, JSON and undo of the Gantt do not change
- A task in the baseline gets a thin bar (3 pixels) in the gap above its bar, from the start to the finish it had there. A milestone there gets a small diamond with only its frame on its date, and a group a bar over the dates from its children there. Tasks added after the baseline get nothing. The bars, the ends of dependency lines, the text and the grab areas do not move, and the baseline follows the height of each bar
- The baseline is drawn behind the dependency lines and the bars, takes no clicks, carries the classes of the task (Styles by condition in Colors), and is in exports. Its color is a CSS variable (gray)
- The tooltip gets a line with the baseline dates and the finish variance. The baseline and variance columns of the table (hidden by default, read-only) show them even while the baseline is hidden, and are in copies and exports. A variance is the working days from the baseline date to the current date by the current calendar, later being positive
- The `ShowBaseline` parameter of the view and the `Baseline` command show and hide it (shown by default), and an event reports the change. It is after the critical path in the context menu, with a check mark, only while a baseline is passed
- The `SaveBaseline` command hands the current snapshot to the app with the `BaselineSaved` event (no default keys, not in the menu), and the app keeps it to pass as the baseline. It is disabled in a read-only view
- A deadline is a downward triangle at the top of the row at the end of its date, with a thin dashed line through the row only, over the bar and the baseline. Its color is a CSS variable (green; the status date line is green too and differs in shape). When the finish is after the deadline, the triangle turns red like violations, apart from delays in color and shape. Groups can have one too
- The tooltip gets a line with the deadline, and when it is missed, how much working time past it the finish is, in the unit of durations (calendar days when only non-working time is past it)

### Constraint marks

- A task with a constraint gets a mark in its row on the date: a thin vertical line through the row (3 px short of the top and the bottom) with short horizontal lines (4 px) toward the side it keeps, opening to the right for lower bounds (`[`), to the left for upper bounds (`]`), and both ways for fixed ones. A start constraint is at the beginning of its date, and a finish constraint at its end. It stands on the date as written, is 1.5 thick, and its color is a CSS variable (gray). Groups get none. Added in 1.5.0
- When the task does not meet its constraint (a manual task, a task with progress, or one loaded that way), the mark turns red, and the bar and the start or finish cell show the violation as other violations do (a red frame, a red underline and the reason in the tooltip)
- The tooltip gets a line with the name of the type and the date (`Must Start On: Mon 11/9/2026`) after the deadline. Exports draw the marks, and forced colors draw them in `CanvasText` (3 thick when violated)

### Tooltips

- The tooltip of a bar is an SVG `<title>` (as in MusselDiagram). It holds the name, the start to the finish, the duration (in the unit of the duration column), the progress, the resources with their units, the task calendar when it is not the project calendar (`Task Calendar: Night shift`, not the calendars of its resources), the reason of a violation when there is one, the delay when the task is late, the slack while the critical path is shown, the baseline while it is shown, the deadline and the constraint
- The app can replace the content with a function that returns text from a task. The text is never parsed as HTML
- Tooltips do not show on touch

Bars drawn by components, split tasks, tasks shown over their group bars, fading the non-working parts of bars, hiding non-working time, several baselines at once, and saving the baseline of only some tasks are added later, when needed.

## ↔️ Dragging bars

Dragging a bar changes its dates and progress, and dragging a selected bar moves all the selected tasks. During the drag, JS moves the preview, and on release it sends one commit (Commit and validation). Dragging up and down in the resource view changes the resource (Resource view).

### Grab areas

| Area | Operation | Applies to |
|---|---|---|
| The progress handle (a small triangle across the bottom edge, at the right end of the completed part) | Changes the progress | Ordinary tasks (one-day tasks included) |
| The left and right ends (the inner 6 px) | Change the start and the finish | Ordinary tasks |
| The middle | Moves the task | Ordinary tasks, milestones, groups |
| The round handles outside the ends | Create a dependency (Dependency lines) | Ordinary tasks, milestones, groups |
| The timeline of the empty row | Adds a new task over the dragged range | The empty row |
| Other background | Moves the time and the rows (pan) | |

- Where they overlap, hits go in this order: the handles of a selected line, the round handles, the progress handle, the ends, the middle. On a bar narrower than 18 px, each end is a third of the width. The round handles and the line handles hit within a radius of 5 px (12 px on touch)
- Handles show while a bar is hovered or selected. On touch, they show while it is selected, with larger hit areas
- A group can only be moved, with its descendants (Scheduling). A milestone can only be moved. The total row cannot be moved
- A task added from the empty row has an empty name and is automatic. The name cell of its row in the table gets selected
- A function, a parameter of the view, can decide for each task whether its dates, progress, dependencies, constraint and other fields can be changed. The handles of the operations turned off do not show, and the cells of the table become input-disabled
- A read-only view does no drags (panning and tooltips stay)

### Starting and canceling

- With the mouse and the pen, a drag starts after pressing and moving 4 px. On touch, it starts by moving after a long press (400 ms), and moving 8 px before that pans. A long press released without moving is a tap
- Esc, a lost pointer capture and a lost focus return to idle without changing the model
- During a drag, no keys other than Esc and the modifier keys are taken

### Snapping

- Snapping counts by the calendar of the task with its resources (Scheduling). JS gets the calendars of the rows whose calendar differs from the project calendar
- In the day precision, positions snap to days first, then to working days
  - Moving: the start goes to the nearest working day in the direction of the move, and the duration (the number of working days) is kept
  - The start end snaps to the next working day, and the finish end to the previous working day. The start never passes the finish (the duration stays 1 or more)
- In the hour precision, positions snap to the units of the lower tier (15 minutes or an hour), then to working time: a start in non-working time goes to the next start of working time, and a finish to the previous end, as C# does, so the bar stays still while the pointer is in non-working time. At tiers coarser than days, the move goes by calendar days keeping the times, to the working day in the direction of the move. The ends stay at least one unit apart (one working day at tiers coarser than days). Added in 2.0.0
- While Alt is held, nothing snaps to working time, and dates fall on calendar days (elapsed time in the hour precision). Moving keeps the number of calendar days (Alt stops snapping, as in MusselDiagram)
- Below 6 pixels per day (the month and quarter tiers), the amount moved is rounded to steps of 7 days before snapping
- Progress moves in steps of 1%. The position on the bar is counted in working days and turned into a ratio (the reverse of Progress in Drawing bars). It does not change over non-working time
- A task drawn on the empty row covers the working time of the cells it touched, or one unit when all of them are non-working

### Moving several tasks

- Dragging the middle of a selected bar moves all the selected tasks, and a bar that is not selected moves alone. A group moves once with its descendants. The ends and the progress handle change only their bar
- The grabbed bar snaps as when it moves alone, and the others move by the working days (working time in the hour precision) between its old and new start, counted by the project calendar, each keeping its duration by its own calendar. While Alt is held, they all move by the same calendar days
- When a moved task or one of its descendants has its dates turned off, the drag is refused at the start, also for the bar of one group: no shadow shows, the pointer shows the "not allowed" shape with the reason beside it, and the reason shows on release

### Preview

- Every moved bar in the drawn rows fades, and a shadow of its new shape shows. The shadows stay until the rendering of the answer to the commit arrives. Pushed successors and group roll-ups are drawn with the answer to the commit
- A label above the grabbed bar shows the new start, finish and duration in the unit of the duration column (the % for progress), after the count when several tasks move. Dates are in the same format as in the table, written by JS with the formats and the calendar it received from the view
- The time range does not change during a drag (Timeline)
- Within 40 px of the left or right edge of the timeline, the time scrolls once the pointer has been farther from that edge, or has moved 4 px (8 px on touch) toward it since it came near it (since the press for a drag that starts near it). The top and bottom edges count apart from the left and right ones, and the count starts over where the drag does not scroll, so a drag that starts near an edge and moves away does not scroll. On touch, only after the finger has moved

### Commit

- On release, the kind of operation (move, start, finish, progress, new task) and its values go to C# once. C# checks them again with the same rules and computes the pushes (Scheduling)
- A drag past a constraint date stops at the date. A drag of the fixed end of a task with a fixed constraint, or of the start of a task that starts as soon as possible with a lower bound, is refused. The bar takes its place with the answer (Constraints in Scheduling)
- With the change preview on, a commit that moves other tasks or adds violations is drawn in place before it is written (Commit and validation)
- When neither the dates nor the progress changed, nothing is sent
- What shows while the answer is awaited, and on rejection, is in Commit and validation

### Keys

- Alt+← and Alt+→ move the selected tasks (one or several) by one working day, and by one working hour in the hour precision. The commands that change the finish by the same step have no default keys, and the app can give them keys (Alt+Shift+→ and Alt+Shift+← are indent and outdent)
- Each key press is one commit

### Click and double-click

- A click or a tap on a bar selects its task (Selection, commands and keys)
- A double-click on a bar runs the "Task information" command (Table input)

Changing parents by dragging across rows, asking the app during a drag whether it is allowed, and movable ranges per task are added later, when needed. The app corrects the dates of a commit with the corrector (Commit and validation).

## 🔗 Dependency lines

Dependencies are drawn as arrows, and are created, selected, deleted, edited and reconnected with the mouse and touch. The predecessor column of the table does the same (Table input). One function of the core decides whether a dependency can be made, with the reason. JS uses it while dragging, and C# at commit (as in MusselDiagram).

### Lines

- A line is an orthogonal polyline with an arrow at the successor. It leaves the end of the predecessor (the right end for FS and FF, the left end for SS and SF) 12 px outwards, and enters the end of the successor (the left end for FS and SS, the right end for FF and SF) from 12 px outside it
- When it can go straight from the exit to the entry, it has 3 segments. Otherwise it has 5, going around along a row border
- An end inside a collapsed group goes to the row of its nearest visible ancestor. A line whose two ends fall on the same row is not drawn
- The lines of violating dependencies are red (Violations in Scheduling). The colors and widths are CSS variables (Colors)
- A line is hit within 5 px on each side
- The stacking order, from back to front: the shading of non-working days → the grid lines → markers and periods → the dependency lines → the bars → the bar labels → the today and status date lines → the progress line → the selected lines → the handles
- A parameter of the view hides the dependency lines (the dependencies stay)

### Creating

- Drag from a round handle outside an end of a bar (the left for the start, the right for the finish) to the other bar. On the other bar, the left half is its start and the right half its finish. The type follows from the pair of the source end and the target end

| Source end | Target end | Type |
|---|---|---|
| Finish | Start | FS |
| Start | Start | SS |
| Finish | Finish | FF |
| Start | Finish | SF |

- A click on a round handle (a tap on touch) enters the "Creating a dependency" state, and a click on a half of the other bar creates it. Scrolling works in between, and Esc or a click on the background gives up
- The lag starts at 0. The type and the lag are changed later in the dialog or in the predecessor column of the table
- The "Link" command links the selected tasks in table order with FS. The "Unlink" command deletes the dependencies between the selected tasks, or all the dependencies of the task when only one is selected (the keys are in Selection, commands and keys)

### While creating

- A preview line runs from the source to the current target (or the pointer). Auto-scrolling at the edges and Esc work as when dragging bars. The line also scrolls at the top and bottom edges
- When the drag starts, C# gives JS the targets that cannot be linked and the reasons. The halves that can be linked are highlighted, and a target under the pointer that cannot be linked shows the "not allowed" look and the reason (the texts are in Languages)
- A label near the pointer shows the names of the predecessor and the successor, and the type
- The targets that cannot be linked are the task itself, its ancestors and descendants, a task already linked to it (in either direction), a task that would make a cycle, the finish of a group (it would be the successor of FF or SF), and tasks whose dependencies are turned off (Dragging bars)

| Released on | Behaviour |
|---|---|
| A target that can be linked | Creates the dependency and commits it (Commit and validation) |
| A target that cannot | Creates nothing and shows the reason |
| Empty space, the round handle it started from | Creates nothing |

### Selecting, deleting and editing

- A click or a tap on a line selects its dependency. A selected line is drawn in the selection color, in front of the other lines
- Delete deletes the selected lines. On touch, a × shown at the target end of a selected line deletes it
- A double-click on a line opens a dialog. It has the names of the predecessor and the successor, a list of types, a lag box, and Delete, OK and Cancel buttons. Enter commits, and Esc closes it. The type and the lag are read as in the predecessor column of the table
- When a change in the dialog is rejected, the dialog stays open with the reason

### Reconnecting

- A selected line has a handle at each end. Dragging a handle onto a half of another bar reconnects that end. The type is decided again from the new pair of ends
- The checks are the same as when creating, and the dependency being moved counts neither for "a task already linked to it" nor for cycles
- Releasing on empty space puts the end back. No handle shows at an end on a task whose dependencies are turned off

### Task path

- With the task path on, the dependency lines of the path of the active task (the row of the active cell, or the selected bar) are colored, as in Task Path of MS Project. The lines toward the task are in the predecessor color, and the lines away from it in the successor color, followed all the way. The bars and lines off the path are dimmed, and the table does not change
- A dependency without slack (the date it asks for is the date the task has) is a solid line, and one with slack a light dashed line. The driving predecessors are the tasks reached back through dependencies without slack, and the driven successors are the tasks that dependencies without slack push (automatic, 0%). A started or manual task has no driving predecessors. Dependencies of a group count for its descendants, as in scheduling
- The path follows the active task. Of several selected tasks, only the active one counts. With a group active, the lines inside the group stay as they are
- The `ShowTaskPath` parameter of the view and the `TaskPath` command turn it on and off (off by default), and an event reports the change. While it is on, its item in the context menu has a check mark
- The core returns the path of a task: the predecessors, the driving predecessors, the successors and the driven successors in table order, the dependencies of the path, and those without slack. Export does not draw the path

### Critical path and slack

- With the critical path on, the tasks whose total slack is at most a limit have a line in the critical color (3 thick) in the gap under their bars, and the dependencies between two critical ends without slack are drawn thicker in the critical color. Milestones and groups get the line too, and a group is critical when a descendant is critical. Completed tasks are left out. The fill, frame and hatching of bars and the table do not change
- The slack is the working days (with fractions) from the current finish to the late finish by the calendar of the task (by the project calendar for groups), found by one backward pass from the project finish (the latest finish), with the current dates as the earliest dates. It is negative when the late finish comes first. Dependencies count the same for automatic and manual tasks and any progress, and a gap before a successor counts as slack of the predecessor. The slack of a group is the smallest slack of its descendants
- The late finish is the earliest of the time from the successors (or the project finish), the time of an upper or fixed constraint (on its working time), and the deadline (up to the end of the working time before a deadline in non-working time). So a task with a fixed constraint and a task that finishes on its deadline have no slack, and a task that finishes after either has negative slack. The deadline of a group counts for all its descendants. Lower constraints, and deadlines after the late finish, change nothing, in multiple critical paths too. A constraint time or a late finish beyond the range of `DateTime` counts as none. Added in 1.5.0
- The limit is a parameter of the view (working days, 0 by default). Another parameter counts from the end of each chain instead of the project finish (multiple critical paths, as in MS Project. A task without successors has its own finish as its late finish)
- While it is on, tasks and milestones with slack have a thin dashed line behind their bars from the current finish to the late finish, with a short vertical line at its end, and the tooltip has a line for the slack. The Slack column of the table (hidden by default, read-only, empty for completed tasks) shows the slack even when the critical path is off, and is in copies and exports
- The `ShowCriticalPath` parameter of the view and the `CriticalPath` command turn it on and off (off by default), and an event reports the change. It is next to the task path in the context menu, with a check mark while it is on. Export draws it while it is on. With the task path on too, lines take the colors of the task path, and the lines under bars and the slack lines stay. Lines with violations stay red
- The core returns the critical tasks and groups, the critical dependencies, and the slack and late finish of each task

Limiting the types that can be created, labels on lines and marks for ends outside the view are added later, when needed. Dependencies have no strength: a task that should follow its predecessors back starts as soon as possible (Scheduling).

## 👥 Resource view

The `ViewMode` parameter of the view switches between the task view (`Tasks`, the default) and the resource view (`Resources`). The `ResourceView` command switches too, and reports it with `ViewModeChanged`. The resource view shows the same Gantt with the same columns, scale and zoom, and lists the tasks under the resources assigned to them. Added in 2.0.0.

### Rows

- The rows are the total row (when shown), the resources without a parent (also those whose parent is missing) in resource order, and the unassigned row last
- Under a resource come the tasks assigned to it directly, then its child resources in order. Only tasks without children and milestones are listed (no groups), in the order of the task view. So a team has the tasks assigned to the team itself first, then its members
- A task with several resources is listed under each of them. An edit in one of its rows changes all of them
- The unassigned row (`Unassigned`, as in MS Project) always shows, also without such tasks, as a place to drop bars. The tasks without resources, and those whose resources are all missing, are listed under it. An app hides tasks with the filter
- A resource row shows only its name, in bold, and its cells cannot be edited. Its background in the table and its band on the timeline are the color of the resource, as light as group rows (the unassigned row uses the group color). A resource with no tasks and no children has no expand mark and draws nothing on the timeline
- The marks, expand all, collapse all and expand to level expand and collapse the resource rows (collapse all collapses the resources with tasks or children). The collapsed resources are kept apart from the collapsed groups (`CollapsedResourceIds`, reported with `CollapsedResourceIdsChanged`), and stay when the view switches. Unknown IDs do nothing
- The filter hides tasks under every resource, and the resource rows stay. The count of hidden tasks counts a task listed several times once
- Switching the view keeps the active task in its place, as the filter does. When the task is listed several times, the first shown row counts, or the collapsed resource row it is inside. Selected tasks and dependencies that the other view does not show leave the selection

### Load

- The load of a resource on a day is the sum, over its tasks, of the units times the working time of the task on that day (by the calendar of the task). Its capacity is its maximum units times its working time on that day (by its calendar). The load over the capacity, above 100%, is overallocated. Load on a day without capacity (a day off of the resource) is overallocated too
- Groups and milestones do not count. The capacity of a team is the sum of the capacities of its members without children, and its own maximum units are not used. Tasks assigned to the team itself count in its load. A team is overallocated on a day when a member is, or when the sum of the loads is over the sum of the capacities
- Loads are judged per calendar day (0:00 to 24:00) where the day overlaps the range asked for. A cell of a week, a month or a quarter is overallocated when one of its days is, and a cell of the hour tier is judged per hour
- An expanded resource row has a cell for each unit of the lower tier with load, with the percentage of the load as a whole number. Cells without load are empty. The cell is the load color (the task color by default), from 15% to 65% strong by the percentage up to 100%, and an overallocated cell is red (75%) with white text. A cell too narrow for its number shows only the color. A day without capacity shows no number. The tooltip of a cell has the name, then the load and the capacity in hours and the percentage (`8h / 4h (200%)`)
- A collapsed person row stacks its bars (Stacking), and a red band of 3 px at the top of the row marks each overallocated cell. A collapsed team row is one row high and has only the load cells of the team
- The name of a resource in the table is red when it is overallocated anywhere in the drawn days (the screen and the margins drawn around it)
- The core returns the work, the capacity and whether a resource is overallocated over any time range (`GetResourceLoad`). There is no histogram pane: the load is in the rows of the resources

### Stacking

- A collapsed person row draws the bars of its tasks in one row, in lanes: by start, each bar goes to the top lane that is free where it is drawn (by days in the day precision, and by times in the hour precision, where a milestone takes the time around its point). The row is as high as its lanes times the row height, in the table too. Task rows keep the row height
- The positions of rows add up their heights. The virtualization, scrolling, the moves of the keys and the hit tests of JS follow the heights
- The bars in lanes can be selected, and select all selects them. Baselines and the old shapes of the change preview are drawn in their lanes too

### Operations

- Task rows work as in the task view: editing cells, dragging bars, the keys and commands that move tasks, undo, copying and pasting cells, filling, the filter, the change preview, export, tooltips and the marks (deadlines, constraints, baselines, the critical path)
- Disabled: indent, outdent, move up, move down, insert, paste of tasks, link, unlink and edit dependency. Rows cannot be dragged, there is no empty row and no task is drawn on it, and dependency lines are not drawn or created. Copy and cut of rows work, and pasting copied rows pastes cells. Expand and collapse, which act on selected groups, do not work
- Pastes and fills skip resource rows and add no tasks
- Delete deletes the tasks. Resources are removed by dropping a bar on the unassigned row or in the resources column. There is no key to change the resource: the resources column changes it from the keyboard
- The selection is a task in a row. The other rows of the selected tasks are drawn selected too, and the active cell is only in the row clicked

### Dragging between resources

- Dragging a bar up or down onto the row of another resource changes the resource, together with a move sideways: one commit and one undo step. Only the resource of the grabbed row is replaced, with its units (a 50% assignment moved to another person stays 50%), and the other resources stay. Dropped on the unassigned row, the resource of the grabbed row is removed. Dragged from the unassigned row, the resource is added at 100%, and assignments to missing resources stay
- The targets are the rows of another resource (its resource row, its task rows and its collapsed row) and the unassigned row with its task rows. Over the total row, the grabbed resource or a resource the task already has, the bar does not move up or down and its preview stays in the grabbed row
- The preview shows in the row under the pointer (in its lane for a collapsed row) with the dates, progress and duration the drop gives on the calendar there, and the other rows of the same task move with it sideways. The view scrolls at its top and bottom edges
- The dates move first, then the resource changes, and an automatic task places its finish again as when its resources change in the table (When a calendar changes in Scheduling). The commit goes as for other drags, with the change of assignments in `TaskChanging`, and is refused as changed when the rows have changed since the drag started. A task with progress can change too. Changing the resource also needs the permission of other fields, and without it the bar moves only sideways
- Several selected bars move together only sideways. Changing resources takes one bar

## 🖐️ Dropping from outside

Wrapping HTML of the app, such as a row of a list of work not yet planned, in `MusselGanttDragSource` lets the user drag it to the timeline of a view to add a task, in the form of MusselCalendar. Added in 2.1.0.

### Drag sources

- A drag source holds a value (a string, such as the ID of the item in the app), a name, a color, and a duration with its unit. It takes no view: the view under the pointer takes the drag, again each time the pointer enters it, so one drag source places into any view
- With the mouse and the pen, the drag starts after moving 4 px. On touch, it starts by moving after a long press (400 ms), and moving before that scrolls the page. Esc, a second finger, a lost focus of the window and a move without the button cancel it
- While a pen is over a drag source, the source gets `data-pen` and does not pan (`touch-action: none`), so a pen drags it as a mouse does. Added in 2.3.0
- Outside a view that takes it, a ghost of one row with the name follows the pointer in the color of the source (none without a name). When the drop is not taken or the drag is canceled, the ghost returns to the source in 200 ms, and disappears at once with reduced motion or when the source is not shown

### Where the task goes

- A view takes the drag over its timeline, the empty row included. Over its other parts (the table, the time scale and the total row), the not-allowed cursor shows and a release adds nothing. A read-only view, a view with `DropEnabled` off or without the timeline, a view of a Gantt bound to a read-only list of tasks, and a view in another operation, awaiting a commit (`Wait`) or showing the change preview do not take it. A filter does not stop it
- The task starts at the unit under the pointer: the day in the day precision, and the unit of the lower tier in the hour precision (the day at tiers of days or coarser). In the day precision, a milestone goes to the end of the working time of the day, as a date entered for it. A start in non-working time goes to the next start of working time, and in the hour precision so does a start at the end of working time, except for a milestone. The finish counts the duration in working time by the calendar of the task. While Alt is held, nothing snaps to working time, and the duration counts calendar days (elapsed time in the hour precision), as when dragging bars (Snapping)
- A duration of 0 makes a milestone. Without a duration, or with a negative one, the task takes one working day, or one working hour in the hour precision. Without a unit, the duration is in the unit of the duration column
- In the task view, a line between rows shows the place, as when dragging rows: after the row above the line under the same parent, or the first child when that row is an expanded group. Over the empty row, the line is at its top. Under a task whose "other fields" are turned off, the line turns red, the reason shows beside the pointer, and a release adds nothing
- In the resource view, the task gets the resource of the row under the pointer at 100% (none on the unassigned row) and goes to the end of the top level. Its finish also counts the calendar of that resource

### Preview and commit

- Over a place that takes it, the copy cursor shows, with a shadow of the new task (a bar, or a diamond for a milestone, with the name and color) and the label of its start, finish and duration as when dragging bars. Within 40 px of the edges of the timeline, the time and the rows scroll on the same conditions as when dragging bars, counted again each time the pointer comes into the timeline, so passing an edge on the way in does not scroll
- On release, the item, the place and the version of the rows go to C# once. The view commits the cell being edited first and takes the focus. C# places the task again with the same rules, and refuses the drop as changed when the rows have changed since the drag started
- The task is added with the same commit as a task drawn on the empty row: the corrector, the change preview, `TaskAdding` and `TaskAdded`, and one undo step (Commit and validation). The operation is `Drop`, and the value of the drag source goes to the corrector and to both events, for the app to fill the new task and to remove the item from its list
- The shadow stays until the answer, and the name cell of the added task gets selected. On rejection, the reason shows at the point of the release

## 🎨 Colors

Colors come from CSS variables and from the CSS color strings that tasks and resources hold (in the same form as MusselCalendar and MusselDiagram). One function of the core decides which task gets which color.

### Color modes

A parameter of the view chooses how colors are decided. The default is Group.

| Mode | Color of a task |
|---|---|
| Task | The first color found going from the task up through its ancestors, otherwise the default color |
| Group | As for Task, except that a group at the automatic color level without a color is treated as having an automatic color |
| Resource | Its own color, otherwise the color of its first resource (the automatic color when the resource has none). Without resources, the default color. A group gets its own color or the default color |

- A color the task holds itself wins over every mode (the same idea as the `Look` of an element in MusselDiagram)
- The default colors of tasks and of groups are separate CSS variables
- The total row always has the default group color
- With several resources, the bar is filled with the color of the first one. Filling with a color per resource is added later, when needed

### Automatic colors

- Automatic colors are the colors of the palette, given out in order (as for the series of MusselChart)
  - Groups: to the groups without a color at the automatic color level (a parameter of the view, the top level by default), in table order
  - Resources: to the resources without a color, in resource order
- Beyond the size of the palette, the colors start again from the beginning of the palette
- The default palette is 8 CSS variables, with the values of `DefaultLight` of MusselChart (`DefaultDark` in dark mode). The app can replace it by passing a list of colors as a parameter of the view. A color in the list that cannot be read becomes the color at the same position of the default palette
- Reordering, adding in the middle and deleting change the automatic colors that come after

### Fills

| Place | Fill |
|---|---|
| The completed part of a bar, a filled milestone | The task color |
| The rest of a bar, a milestone with only its frame | A light color made by mixing the task color with the background color (35% task color by default) |
| The frame of a group bar | The group color |
| The dashed frame of a manual task | The task color |
| The background of group rows (in the table and the timeline) | A light color made by mixing the group color with the background color (12% group color by default) |

- Light colors are made with CSS `color-mix` (oklch), and the mixing ratios are CSS variables. In browsers without it, `@supports` uses the same ratio as the opacity
- In dark mode, the background color mixed in is dark too
- Dependency lines, the task path, the critical path, violations, the selection, the today and status date lines, the progress line, markers and periods, the baseline, deadlines, the delay marks of the table and the shading of non-working days do not use task colors. Each has its own CSS variable
- No text is written inside bars, so the text color is always the text CSS variable (the shared `--mussel-primary-text` by default)

### CSS variables and dark mode

- Colors are CSS variables, which the app changes from any selector. The Gantt variables (`--mussel-gantt-…`) default to the shared `--mussel-primary-text`, `--mussel-muted-text`, `--mussel-grid-line` and `--mussel-font-family`
- The variables are the default colors of tasks and groups, the 8 colors of the palette, the 2 ratios of the light colors, the frame of bars (width and dashes), the background of rows, non-working days, today, the status date, markers, periods (the fill and the label text), delays, the progress line, dependency lines, the task path (predecessors, successors and the dimming), the critical path (lines and slack), the baseline, deadlines, constraint marks, violations, the selection, the background, the grid lines (lower and upper tiers), the line at the border of the frozen columns, and the Saturday and Sunday text of the header. Their names and defaults are in [API.md](API.md)
- `mussel-dark` on a container or on the view switches to the dark values
- How the colors of tasks and resources are checked is in Model (only CSS color syntax is accepted)

### Legend

- There is no legend component. The view returns the sources of the colors in the current mode (groups or resources) and their colors, and the app builds a legend from them
- The colors are CSS color strings, and automatic colors are CSS variables (`var(--mussel-gantt-palette-N)`). For a legend outside the view, the class `mussel-gantt-colors` on its container gives it the same color variables as the view (dark mode switches with `mussel-dark`)
- Readable colors passed in the `Palette` parameter of the view come back as color strings, not as variables (outside the view, the variables set on the elements of the view do not apply)

### Styles by condition

- The `TaskClass` parameter of the view takes a function from a task to CSS class names separated by spaces. The classes go on the bar, the baseline and the table row of the task, and on its rows in exports. Names that are not CSS class names (letters, digits, `-` and `_`, starting with a letter, `_`, or `-` and a letter) and names starting with `mussel-gantt-` are left out. The function is called again when the tasks or the function change
- The view also adds state classes to bars and rows: `mussel-gantt-is-complete`, `mussel-gantt-is-in-progress` and `mussel-gantt-is-not-started` from the progress, `mussel-gantt-is-late` and `mussel-gantt-is-ahead` when there is a date of progress (even with the stripes turned off), and `mussel-gantt-is-critical` while the critical path is shown. Groups and the total row use their rolled-up values, and the total row gets only the state classes
- The app's CSS changes the look through CSS variables on those classes. For bars: `--mussel-gantt-fill` (the color), `--mussel-gantt-rest-mix` (the lightness of the rest), `--mussel-gantt-frame-width` and `--mussel-gantt-frame-dash` (a frame and its dashes), `--mussel-gantt-bar-height` and `--mussel-gantt-bar-radius`, and `--mussel-gantt-baseline` (the color of the baseline). Milestones and one-day circles keep the height of the whole view. For rows: `--mussel-gantt-text` (the text of the row, the bar label and the exported cells) and `--mussel-gantt-row-background` (the background of the row, over the group color, with the selection, the active cell and cell ranges on top). The rows of the timeline are not filled
- A selector of the class alone (`.late { … }`) reaches the bar, the baseline, the row and the export. The parts inside bars are not part of the contract
- The frame of a violation stays red and solid. In forced colors, colors set through classes give way to the system colors, and frames, dashes, heights and radii stay
- The legend returns only the color sources of the color mode, without the colors of classes

Classes for dependency lines are added later, when needed.

## 🖱️ Selection, commands and keys

### Selection

- Tasks and dependencies can be selected. The table and the timeline share one selection
- The selected tasks are the tasks in the rows of the cells selected in the table. The table has an active cell and one range (as in MusselSheet), and whole rows can be selected too

| Operation | Selection |
|---|---|
| A click on the number column, Shift+Space | Selects whole rows. Shift selects a range in table order, and Ctrl adds or removes one row at a time |
| A click or a tap on a bar | Selects only that task, and moves the active cell to its row (the column stays). Ctrl adds or removes, and Shift selects a range in table order |
| A click or a tap on a line | Selects only that dependency, and clears the task selection. Ctrl adds or removes |
| Ctrl+A | All the shown tasks |
| A click on the background | Clears the dependency selection (the active cell of the table stays) |

- Esc does only one thing per press, in this order: cancels a drag, cancels input, cancels creating a dependency, clears the selection
- The view holds the selection, and undo does not record it. An event reports a change 50 ms after the last change (as in MusselSheet)
- JS holds the selected rows as row ranges, with added rows and removed rows. For rows that are not drawn, C# turns the row ranges into the list of tasks
- Tasks hidden by collapsing or the filter, and deleted tasks and dependencies, leave the selection

### Command registry

- It has the same form as in MusselDiagram. A command has a name, a display name, keys, whether it is enabled, a checked state, and what it does, and the app can add its own commands. For built-in commands, keys can be changed and removed, an enabled check can be added, and what they do can be replaced
- The enabled and checked states are checked again whenever the selection, the Gantt or the state of the view changes, and an event reports it
- Display names follow the texts of the language (Languages). There are no toolbar or menu components. The app builds them from the registry
- There are also commands shown only in the context menu: edit dependency (`EditDependency`, which opens the dialog), and hide column and show column (`HideColumn`, `ShowColumn`, which take the column as the argument)

| Command | Name | Keys |
|---|---|---|
| Undo, redo | `Undo`, `Redo` | Ctrl+Z; Ctrl+Y and Ctrl+Shift+Z |
| Cut, copy, paste | `Cut`, `Copy`, `Paste` | Ctrl+X, Ctrl+C, Ctrl+V |
| Insert task | `InsertTask` | Insert |
| Delete | `Delete` | Delete with rows or lines selected, Ctrl+Delete |
| Indent, outdent | `Indent`, `Outdent` | Alt+Shift+→, Alt+Shift+← |
| Move up, move down | `MoveUp`, `MoveDown` | Alt+Shift+↑, Alt+Shift+↓ |
| Link, unlink | `Link`, `Unlink` | Ctrl+F2, Ctrl+Shift+F2 |
| Set automatic, set manual | `SetAuto`, `SetManual` | Ctrl+Shift+A, Ctrl+Shift+M |
| Expand, collapse | `Expand`, `Collapse` | Alt+Shift+=, Alt+Shift+- (also with + and - on the numeric keypad) |
| Expand all, collapse all, expand to level | `ExpandAll`, `CollapseAll`, `ExpandToLevel` | Alt+Shift+* on the numeric keypad; —; — |
| Task information | `TaskInformation` | Shift+F2 |
| One working day earlier, later | `MoveEarlier`, `MoveLater` | Alt+←, Alt+→ |
| Finish one working day earlier, later | `EndEarlier`, `EndLater` | — |
| Zoom in, zoom out, default zoom, fit all | `ZoomIn`, `ZoomOut`, `ResetZoom`, `ZoomToFit` | Ctrl+Plus, Ctrl+Minus, Ctrl+0, Ctrl+Shift+H |
| Go to today, to the selected task, to the start, to the end | `ScrollToToday`, `ScrollToTask`, `ScrollToStart`, `ScrollToEnd` | — |
| Select all | `SelectAll` | Ctrl+A |
| Reschedule | `Reschedule` | — |
| Task path | `TaskPath` | — |
| Critical path | `CriticalPath` | — |
| Baseline, save baseline | `Baseline`, `SaveBaseline` | — |
| Change preview | `ChangePreview` | — |
| Reapply filter, clear filter | `ReapplyFilter`, `ClearFilter` | Ctrl+F3, F3 |
| Resource view | `ResourceView` | — |

- Insert, delete, indent, outdent, move up and down, link, unlink, set automatic and manual, and moving earlier and later act on the selected tasks, as one change even for several tasks. Indent, outdent and move up and down move only the tasks whose ancestors are not selected
- Delete deletes the selected tasks (with their descendants) and dependencies (Model). Delete with cells selected clears values (Table input)
- Expand and collapse act on the selected groups. Expand to level takes the level (1 to 9) as its argument
- Task information is enabled only when the app has replaced what it does (there is no built-in dialog)
- Reschedule pushes all the moving tasks again (Scheduling)
- Task path turns the task path on and off, and is checked while it is on (Task path in Dependency lines)
- Critical path turns the critical path and slack on and off, and is checked while it is on (Critical path and slack in Dependency lines)
- Baseline shows and hides the baseline, is checked while it is shown, and is enabled while a baseline is passed. Save baseline hands the current snapshot to the app (Baseline and deadlines in Drawing bars)
- Change preview turns the change preview on and off, is checked while it is on, and is disabled in a read-only view (Commit and validation)
- Reapply filter and clear filter are enabled while a filter is set (Filtering in Table)
- Resource view switches between the task view and the resource view, is checked in the resource view, and is not in the context menu. Only this command raises `ViewModeChanged`. The commands the resource view disables are in Resource view. Added in 2.0.0
- The keys of cell input in the table (F2, Enter, Tab, arrows, Ctrl+D, Ctrl+Enter, Ctrl+; and so on) are in Table input, and are not commands

### Keys

- Keys follow the rules of MusselDiagram. The view takes them only when it has the focus, and JS matches them and stops only the keys of enabled commands. While the view waits for C#, keys are held and run in order after the answer. JS runs the zoom commands at once. C# runs select all and the scroll commands (only C# knows the tasks and dates of rows that are not drawn)
- During input and edit in a cell, the keys used for typing go to the input (as in MusselSheet)
- Letter and digit keys are matched by `e.code`, whatever the keyboard layout. `+`, `-` and `*` are matched by the character or by the numeric keypad, and Shift does not count for them
- Ctrl+V is taken through the paste event. When the text on the clipboard is still the one copied, the tasks are pasted (Copying and pasting tasks)

### Context menu

- It opens by right-click on a cell, a row, a column header, a bar, a line or the background, by Shift+F10, or by the menu key. A right-click outside the selection first selects there. A right-click on a column header does not change the selection. It does not open on touch
- The task items are cut, copy, paste, insert task, delete, indent, outdent, link, unlink, task path, critical path, baseline and change preview (with a check mark while each is on; the baseline only while one is passed) and task information. The line items are open the dialog and delete
- The column items are hide this column, and show that column for each hidden column (with its header text). Opened on a column header, the menu has only the column items, and opened on a cell, it has them after the task items (they work from the keyboard too, as the cell menu of MusselSheet has the column commands). For a column that cannot be hidden, the hide item is disabled
- The app can hide items and add items at the end (in the same form as `Menu.Hidden` and `Menu.Items` of MusselSheet). Opening, keys and closing are as in MusselSheet
- C# decides the items and whether each is enabled every time the menu opens, and JS draws them (one round trip per opening)

### Click events

- Events report clicks and double-clicks on bars, rows, lines and the background, with the position and the modifier keys (in the same form as `ElementClicked` of MusselDiagram)
- The built-in double-click actions are editing for a cell, "Task information" for a bar, and the dialog for a line

### Copying and pasting tasks

- Copying with whole rows selected keeps a copy of the selected tasks (groups with their descendants) in the view, together with the dependencies whose ends are both in the copy, and the assignments. The text of the same rows also goes to the OS clipboard, separated by tabs
- On paste, when the text on the OS clipboard is still the one copied, the tasks are pasted, and otherwise the text is pasted into the cells (Table input)
- The tasks are added before the selected row, under the same parent as that row, in the tree shape they were copied in and with new IDs, and the added tasks are selected. Their deadlines, modes, constraints, calendars and assignments with units are copied as they are (assignments to resources deleted since are left out)
- Cut is a copy and a delete in one change

### Read-only

- A `ReadOnly` view disables the editing commands (undo and redo included). Selection, copy, expanding and collapsing, filtering, hiding and showing columns, zooming, scrolling, task information and the menu (with the editing items disabled) stay
- The per-task permissions (Dragging bars) apply to commands too. A task with "other fields" turned off cannot be deleted, indented, outdented, moved up or down, or dragged as a row either

A delete button on bars, box selection, and moving tasks to and from another Gantt are added later, when needed.

## 🚦 Commit and validation

A user operation is shown by the browser first, then checked by C# and written to the model (as in MusselDiagram). Changes through the methods of the app pass no events (Model).

### Commit flow

On release, on a cell commit, and when a command runs, JS sends the operation and the selection of that moment to C#, once. Drags and cell commits also send the version the operation started from.

| Order | Step | Reason for rejecting |
|---|---|---|
| 1 | For an operation that sends a version, nothing has changed what it writes (the dates and progress of tasks, dependencies, cell values, and for dragging rows the tasks, their parents and order) since that version. Earlier commits of the same view do not count, but commands and undo of the same view do | Outdated |
| 2 | The text is read, and the rules of the model and the per-task permissions (Dragging bars) are checked | Unreadable, against the rules, turned off |
| 3 | The corrector of the app corrects the tasks the operation changed, and the corrected tasks pass the rules again (Correcting tasks) | A finish before the start, not allowed |
| 4 | Pushes and group roll-ups are computed (Scheduling) | A date out of range, a date fixed by a constraint or by as soon as possible |
| 5 | With the change preview on, when other tasks change dates or violations increase, the view draws what will be written and waits for the user (Change preview) | Canceled by the user, without a reason |
| 6 | The before event (`…ing`). It gets what will be written (the values before and after, pushed successors and roll-ups included). `Cancel` stops the operation, and a reason can be returned | The reason of the app, otherwise "Canceled" |
| 7 | The model is written. Dependent changes are in the same change | — |
| 8 | The after event (`…ed`) and `Gantt.Changed` | — |

- When the result leaves the Gantt as it was (an earlier start held at its constraint date, for example), the commit is accepted and steps 5 to 8 are skipped
- When a commit is rejected, the commits sent before JS received that answer are rejected too, without a reason (as in MusselDiagram)
- When the Gantt changes while step 5 or 6 is awaited, steps 1 to 4 run again (the preview is drawn again)
- Checks that wait (asking a server, for example) belong in step 6
- A fill raises `Filling` before step 1 (Table input)

### Events

| Operation | Before | After |
|---|---|---|
| Dragging bars and keys (move, start, finish, progress) | `TaskChanging` | `TaskChanged` |
| Cell commits (pastes, the ranges of Ctrl+D and Ctrl+Enter, fills, and input into the empty row included) | `CellCommitting` | `CellCommitted` |
| Adding a task by dragging on the empty row, and dropping a drag source | `TaskAdding` | `TaskAdded` |
| Creating a dependency (by dragging or by two clicks) | `Connecting` | `Connected` |
| Reconnecting | `Reconnecting` | `Reconnected` |
| Editing in the dependency dialog | `DependencyCommitting` | `DependencyCommitted` |
| Delete, cut | `Deleting` | `Deleted` |
| Pasting tasks | `Pasting` | `Pasted` |
| Dragging rows | `TaskReordering` | `TaskReordered` |

- The before events carry what will be written, and the after events what was written and the snapshot. Tasks and dependencies deleted along with it are included
- The cell events carry the operation: `Fill` for fills, otherwise `Cell`. So do the adding events: `Drop`, with the value of the drag source, for drops, otherwise `AddTask`
- The insert, indent, outdent, move up and down, link, unlink, automatic and manual, and reschedule commands raise no before or after events, but still pass the rules. To stop them, disable the command (Selection, commands and keys). The change preview still shows for them, except for reschedule
- Undo and redo pass neither the rules nor the before and after events (Undo)
- An exception from a handler reaches `ErrorBoundary`, as with an ordinary Blazor event, and JS gets a failure

### Correcting tasks

- `TaskCorrector` of the view is a synchronous function. It gets the operation, the task before (`null` for a new task), the task after the operation, the snapshot and, for a drop, the value of the drag source, and returns the task to use, made with `with`. It is the `Corrector` of MusselSheet, returning a task instead of a value. Added in 1.4.0
- It is called for each task the operation changes directly: dragging bars (move, start, finish, progress), the keys and commands that move tasks or change their finish, cell commits (pastes, Ctrl+D, Ctrl+Enter and input into the empty row included), fills, and new tasks (drawn on the empty row, dropped, the insert command and pasted tasks). The operation tells them apart (`Command` for the insert command, `Fill` for fills, `Drop` for drops). The order of the calls is not fixed
- It is not called for pushed successors and group roll-ups, moving rows, indenting, outdenting, moving up and down, automatic and manual, linking and unlinking, the dependency dialog, deleting (clearing cells with Delete included, as in MusselSheet), undo and redo, writes of the app and what a binding takes in, loading, and rescheduling
- Pushes and roll-ups are computed from the corrected tasks, so the before event, what is written and the undo step all have the corrected values, and `Gantt.Changed` comes once. Since the start and the finish come back together, a corrector can move a task and keep its duration. It gets the operation and the task before, so it can correct in the direction the task moved (so that Alt+→ is not stuck)
- A changed ID or parent refuses the operation. The corrected task passes the rules again: a finish before the start is refused as such, and other breaks (the dates of a milestone, progress out of range, a color, resources) as not allowed. The corrector is called for groups too, to correct their names and notes, but their corrected dates and progress are not used, since they come from the children
- When the Gantt changes while the before event is awaited, the operation is computed again (Commit flow), so the corrector can be called more than once for the same task in one operation
- The provisional display stays until the rendering of C# arrives, and a corrected task then moves to the corrected place once. Nothing is asked during a drag

### Change preview

- With the change preview on (`ShowChangePreview` of the view and the `ChangePreview` command, off by default), a commit of the view stops after pushes and roll-ups are computed when the dates of tasks without children other than its own change (its own are the tasks it writes and their descendants) or when violations increase. A change of group roll-ups alone does not stop it. Added in 1.5.0
- It covers every commit of the view: dragging bars and handles, moving several tasks and groups, drawing lines, cell commits, pastes and fills, the keys and commands that move tasks, the dependency dialog, delete, indent and outdent, and the mode and constraint columns. Undo and redo, the methods of the app, what a binding takes in, loading and the reschedule command do not stop
- The timeline draws the moved tasks at their new places with a frame in the selection color, and their old shapes faded (0.3) under the bars, as the shadows of a drag. New violations are red. The table shows the new start, finish and duration in bold with an underline in the selection color, and the off-screen indicators of moved tasks take the selection color
- A small band 12 px below the release point (the active cell for cells and commands), or above it when there is no room, inside the view, shows the number of tasks without children that move and the number of new violations, with Confirm and Cancel. Enter confirms (or presses the focused button), Esc cancels, and Tab and Shift+Tab move between the buttons
- While it shows, no other edit is taken. Scroll bars, the wheel, column widths, the splitter, the zoom keys, tooltips and off-screen indicators still work. Group toggles, right-clicks and double-clicks do not. A drag, a line or an edit in progress when it shows is canceled
- Confirming goes on with the before event. Canceling refuses the commit without a reason and without `CommitRejected`. When the Gantt changes while it shows, the preview is computed again, and closes when the commit is refused or no longer changes anything. Replacing or disposing the Gantt cancels it
- There is no way to skip it for one commit (a modifier key, for example). While it shows, `data-version` on the root stays at the current snapshot

### Waiting

| `CommitMode` | Behaviour |
|---|---|
| `Optimistic` (default) | JS shows the result at the release, and takes the next operation without waiting for the answer. When the commit is rejected, the result is undone and the reason shows |
| `Wait` | JS shows the result with the awaiting commit look, and starts no new editing operation until the answer arrives (scrolling, zooming and hover still work). When the commit is rejected, the result is undone and the reason shows |

- With `Optimistic` too, a commit that shows the change preview waits for its answer
- JS shows the results first for dragging bars, for creating and reconnecting dependencies, and for text typed in cells. Pushes, roll-ups and the results of commands are shown by the rendering of C# in both modes
- A rejection in a cell follows `ValidationMode` (Table input). The dependency dialog stays open with the reason (Dependency lines)
- When the commit call fails (the connection is lost, for example), the result is undone as for a rejection. A commit without an answer within 60 seconds counts as failed, and an answer that arrives later does nothing. The time while the change preview shows does not count, and the 60 seconds start again when it closes

### On rejection

- JS removes the provisional display and returns to the current snapshot
- The reason shows next to where the operation happened, until the next operation starts or for 3 seconds. CSS can change its look (the texts are in Languages)
- `CommitRejected` reports the operation and the reason (for notifications of the app, for example)

### Provisional display and late results

- Until the rendering of the snapshot after the commit arrives from C#, JS keeps the provisional display. Each rendering carries its snapshot number, which tells JS which one has arrived (as in MusselDiagram)
- A task that two commits, or a commit and the current drag, wrote follows the later writer. Overlaps within the round trip of an answer are left as they are, since the final state is right

### Whole-schedule check

- The list of violations (Scheduling) and the errors fixed while loading (Saving and export) can be read without a view too. The app decides when to look at them

Concurrent editing is not a goal for now (added later, when needed). The app builds syncing with a server and saving versions with `Gantt.Changed` and JSON.

## ⏪ Undo

The Gantt (`Gantt`) holds one undo history, which every view of the Gantt goes through. A step does not hold snapshots. It holds the values before and after of the tasks, dependencies and resources it changed (only after for added ones, only before for deleted ones), the siblings that tell where a row was, and the calendars and the status date before and after. Changed in 2.3.0 (a step was the snapshots before and after).

### What is recorded

| Origin | Recording |
|---|---|
| `User` | One step per commit |
| `Api` | By default, one step per call (one step for a `BeginUpdate` scope). The history mode can be chosen when writing |
| `Undo`, `Redo` | Not recorded. They move through the history |
| `Load` | Not recorded. It clears the history |

| History mode | Behaviour |
|---|---|
| `Record` (default) | Recorded as one step |
| `Skip` | Not recorded (updates from a server, for example) |
| `Merge` | Merged into the previous step (when writing in an after event right after an operation, for example). Without a previous step, or when there are steps to redo, the same as `Record` |

- The history mode is passed to the methods and to `BeginUpdate`. The changes inside a scope follow the mode of the outermost scope
- A step includes the dependent changes (pushed successors, the descendants and dependencies of deleted tasks, the assignments and children of deleted resources, the tasks and resources of deleted calendars). One drag, one cell commit and one range paste are one step each
- Changes with nothing different before and after are not recorded. The selection, collapsing, zooming, scrolling, the widths and visibility of the columns and the width of the table are not in the Gantt, so they are not recorded
- Recording a step clears the steps to redo. `Skip` changes do not clear them
- The history keeps up to `UndoLimit` steps (default 100), dropping the oldest
- Code that builds a Gantt writes with `Skip`, or clears the history with `ClearHistory` when it is done

### Changes that are not recorded

- A `Skip` change is not undone. The steps in the history stay as they are, and undo and redo leave what a `Skip` change wrote. When the top step to undo or redo would no longer change anything, it is removed
- Undo sets back, field by field, only what still has the value after the step. Redo sets only what still has the value before the step. Tasks, dependencies and resources that a `Skip` change deleted do not come back
- Undo deletes the tasks the step added, with their descendants and dependencies. It brings back the tasks the step deleted, with theirs, when their parent still exists: before the first sibling that came after them and still exists, or at the end of the children of the parent
- When a dependency no longer fits after undo or redo, pushing does not run again. It shows as a violation
- Renaming the ID of a task or a resource (`RenameTask`, `RenameResource`) is not recorded. The ID is renamed in every step of the history too, so undo and redo go on with the new ID. `Gantt.Changed` reports the pairs of old and new IDs (`RenamedTasks`, `RenamedResources`)

### Undo and redo

- Undo sets what the step changed to the values before it, redo to the values after it (what `Skip` changed stays, see above). Both get a new snapshot number, and `Gantt.Changed` reports them with the origin `Undo` or `Redo`
- They pass neither the rules nor the before and after events, and compute no pushes (Commit and validation)
- When a command of a view runs them, that view selects the tasks the step changed that still exist (not the pushed successors)
- The app can call `Undo` and `Redo` too. `CanUndo` and `CanRedo` tell whether they can run (for enabling commands)
- They are not taken during a drag, or while a commit is awaited with `Wait`. With `Optimistic`, they run after the commits that wait for an answer
- During input and edit in a cell, Ctrl+Z and Ctrl+Y undo and redo inside the editor (as in MusselSheet)

Names for steps and saving the history are added later, when needed. To go back to what was saved (discarding changes), the app loads the saved JSON.

## 🔌 Binding to app objects

An app that keeps its schedule in its own classes (for a database, for example) can bind the model to them, instead of converting back and forth (as `Sheet.Bind` of MusselSheet). The model stays the source of truth: views edit the model, and the binding writes the changes to the objects. Added in 1.4.0.

### Binding

- `Gantt.Bind(source, lists)` binds an object of the app. In the function `lists`, `Tasks`, `Dependencies`, `Resources` and `Assignments` bind its lists (each one is optional), with an expression for each property of the items (`x => x.Title`). The expressions are properties only. Changed in 2.3.0 (the lists were bound and read one by one after `Bind(source)`)
- Tasks bind the ID, name, kind, start, finish, deadline, progress, mode, constraint, parent, order, notes, color, calendar and ignore resource calendars. Dependencies bind the predecessor, successor, type, lag and lag unit. Resources bind the ID, name, color, calendar, maximum units and parent. Assignments are a list of pairs of a task and a resource with units, and the order of the resources of a task is the order of the list
- IDs are strings, `int`, `long` or `Guid`, and the ID of a task is the text of the value. The parents and calendars are the nullable type of the same kind (`null` is the top level, or no calendar). A calendar ID the property cannot hold is refused, as a parent is. Dates are `DateOnly` or `DateTime`: a `DateOnly` is read with the start or the end of the working time of its day (Tasks in Model), and written back as the date of the time. The date of the current time keeps the time. The lag is `int` or `double`. For other types, the app adds a property that converts them
- Without bound units, an assignment keeps the units of the task (100 for a new one). In the list of resources, a child may come before its parent
- The constraint binds two properties, the type (`GanttConstraintType?`) and the date, with `Constraint(type, date)`. An item with only one of them is read as no constraint, and is not written back while the constraint of the model stays as read from it (so a value half entered is kept). A changed constraint writes both, and a removed one empties both. Added in 1.5.0
- The calendars and the status date are not bound, since the view does not edit them. The app sets them with `SetCalendar`, `SetCalendars` and `SetStatusDate`
- Binding reads all the lists once, when the function ends: the contents are replaced, the history is cleared, and the Gantt counts as saved (`Gantt.Changed` with `Load`). Dates are computed after every list is read, so the calendars of the assigned resources count from the start. Group roll-ups and pushes computed on reading are written back to the items. A list cannot be added later
- A Gantt has one binding at a time, and cannot be bound inside `BeginUpdate`. `Dispose` ends the binding. While bound, loading JSON throws, since the text IDs of JSON cannot go into integer IDs
- It works with Native AOT: the type parameters carry `DynamicallyAccessedMembers`, and the properties are read and written through delegates

### Hierarchy and order

- Tasks are a flat list with the ID of the parent. With the order property bound, siblings are sorted by it, from 0 within each parent (as `parentIndex` of Bryntum). Moving a task rewrites only the numbers of the siblings of its old and new parent, and does not move the items in the list. Numbers that overlap or skip are read in their order (equal numbers in the order of the list) and kept until that parent changes next
- Without the order property, siblings are in the order of the list, and moving rows, indenting, outdenting and new tasks move the items in the list too. The items of the descendants that follow the item move along with it. In a list that is not grouped by parent, only the item itself moves. A move inside the list (`ObservableCollection.Move`) is then taken in as a move of that task among its siblings. Moves inside the list of resources are not taken in

### New items and IDs

- New items are made by `Create` of the list, or by the constructor without parameters. A new ID is 16 hexadecimal digits for strings and a new `Guid` for `Guid`. For integers the app sets the ID in `Create` (a temporary negative number, for example). An item without an ID or with an ID in use is refused as not allowed
- When the app changes the ID of an item (after saving, for example), the task or resource is renamed, and the parents of its children, the ends of dependencies, the assignments and the IDs in the undo history follow. `RenameTask` and `RenameResource` do the same without a binding
- Deleting removes the items from the lists, with the descendants, dependencies and assignments that go along. Undo puts the same items back at the same places
- A read-only list (`ReadOnlyCollection`, for example) cannot add or remove items. The view shows no empty row and disables the commands that add or delete tasks, and the methods that would add or delete throw. Changes of the list under a `ReadOnlyObservableCollection` are still taken in

### Writing back

- Each change of the model is written to the bound properties right away, before `Gantt.Changed`: operations of the user, methods, and undo and redo, with pushed successors, group roll-ups, and the descendants, dependencies and assignments deleted along with it. Notifications caused by its own writes are ignored
- Dependencies, resources and assignments change in the view too (drawing lines, the predecessor and resource cells, a new resource from an unknown name), so they are written back too

### Taking in changes of the app

- Changes of the objects come in through `INotifyPropertyChanged` and `INotifyCollectionChanged`, and through `Refresh()` for plain objects. A notification reads only the items it names, and `Refresh()` reads all of them. They count as writes of the app: pushes are computed and written back to the other items, and they are not recorded in the undo history (`Skip`, like updates from a server)
- Values that depend on each other, such as the start and the finish, are changed inside `BeginUpdate`, and are taken in together when the outermost scope ends. Values that break the rules throw, as with the methods
- Inside `BeginUpdate`, the methods called in the scope do not write to the items the app changed. When the outermost scope ends, those items are read as they are, so their values win over those writes. Changed in 2.3.0 for assignments (the writes overwrote them)
- Values the rules move (a start held at its constraint date, for example) are written back to the item. When the Gantt stays as it was, they are written back without `Gantt.Changed`
- Replacing or resetting a list reads everything again and clears the history
- Replacing an item in a list with another item with the same ID (at its index, or before one `Refresh()`) reads the other item again as the same task or resource, which keeps its child tasks, dependencies and assignments
- An item that is in a list twice is refused until one of them leaves, and the changes of the other items are still taken in. Changed in 2.3.0 (the other changes of that list were refused)
- Removing the item of a parent removes the child tasks and their items too. A child that gets another parent in the same intake stays. The assignments of the tasks and resources removed in the same intake go with them. Values the app changes inside `Changed` are taken in right after. ID changes are applied before the other changes
- To go back to what was saved, the app reads its data again and calls `Refresh()`

## 💾 Saving and export

The core saves and loads Gantts as JSON. The view exports SVG, PNG and JPEG (in the same form as MusselDiagram).

### Saving and loading JSON

- `Save` writes the current snapshot as JSON, and `Load` reads JSON and replaces the contents of the Gantt (with the origin `Load`; the undo history is cleared, and no pushes are computed). Both take streams; `ToJson` and `LoadJson` use strings
- Reading and writing are source generated, and work with trimming and Native AOT

| Field | Content |
|---|---|
| `format` | `"mussel-gantt"` |
| `version` | The version of the save format (now 4) |
| `tasks` | The array of tasks, in table order, with the parent as an ID in `parent` |
| `dependencies` | The array of dependencies |
| `resources` | The array of resources, in resource order |
| `calendars`, `projectCalendar` | The calendars (the ID, the name, the base, the working times, the days of the week and the date entries), and the ID of the project calendar. Not written while the only calendar is the default one |
| `statusDate` | The status date |

- Fields have short lower-case names. Fields without a value, and default values, are not written. The details are in [API.md](API.md)
- Times are `yyyy-MM-ddTHH:mm` (with seconds when they have them), the dates of calendars `yyyy-MM-dd`, and working times `HH:mm` (`24:00` for the end of a day). Dependency types are written as names (`FS` and so on), lags as a value and a unit (`d`, `ed`, `h`, `m`), and days of the week as English names, whatever the language
- The start, finish and progress of groups are not written (they come from the descendants), and are not read when present
- Data is written with the `JsonTypeInfo<T>` of the type passed to the Gantt. `JsonElement` data is written as it is
- The deadline of a task is `deadline`. JSON without deadlines is read as before
- The constraint of a task is `constraint`, with `type` (`startNoEarlierThan`, `startNoLaterThan`, `finishNoEarlierThan`, `finishNoLaterThan`, `mustStartOn`, `mustFinishOn`) and `date`. The mode is `mode` (`manual`, `asSoonAsPossible`; automatic is not written). The names are read in any case, and abbreviations (`SNET` and so on) are not read. The constraint of a group is written and read as it is. JSON without constraints is read as before
- Assignments are `assignments`, with `resource` and `units` (not written at 100). The calendar of a task is `calendar`, and ignore resource calendars is written only when on. A resource has `calendar`, `maxUnits` (not written at 100) and `parent`
- Unknown fields are skipped when reading

### What loading fixes

When the text is not JSON, the `format` differs, or the version is missing, less than 1 or newer than the current one, loading throws and the Gantt does not change. Otherwise, the parts that break the rules of the model (Model) are fixed as follows, and the fixes come back as a list of issues.

| Problem | Fix |
|---|---|
| Duplicate IDs | The first one stays, and the later ones are dropped (error) |
| A parent that does not exist, and parent cycles | The task goes to the top level (error) |
| A milestone with children | Its kind becomes task (error) |
| A missing or unreadable date of a task without children | The task and its dependencies are dropped; so is a group whose children were all dropped (error) |
| A finish before the start, and a finish of a milestone that differs from its start | The finish is set to the start date (error) |
| Progress outside 0 to 100, or not an integer | Brought into the range and rounded down (error) |
| A dependency with an end that does not exist, on the task itself, between an ancestor and a descendant, or with an unknown type or unit | The dependency is dropped (error) |
| A second dependency between the same two tasks, FF or SF with a group as the successor, and a dependency that makes a cycle | The later one is dropped (error) |
| A lag out of range | Brought into the range (error) |
| An assignment to a resource that does not exist, and a second assignment of the same resource | Removed (error) |
| Units or maximum units that are not an integer of 0 or more | Set to 100 (error) |
| A parent of a resource that does not exist, and parent cycles of resources | The parent is removed, in the order of the list where a cycle would close (error). A child may come before its parent |
| A calendar with the same ID as an earlier one | Dropped (error) |
| A base calendar that does not exist or has a base itself | The base is removed (error) |
| Working times or days of the week that break the rules, a calendar without a working day of the week, and date entries for the same date | The working times and days of the week go back to the default, and so do the days of the week when the calendar with its base has no working day. Of the date entries, the first one stays. One issue per calendar (error) |
| A project calendar that does not exist | The first calendar (warning) |
| A task or a resource pointing to a calendar that does not exist | The ID is kept, and the project calendar counts (warning) |
| A color that cannot be used | The color is removed (warning) |
| Data the data type cannot read | Kept as `JsonElement` (warning) |
| A deadline that cannot be read | The deadline is removed (warning) |
| A constraint with an unknown type or a date that cannot be read | The constraint is removed (warning) |
| A `null` in an array | Skipped, without an issue |

- Dates that do not meet a dependency or a constraint are not fixed, and stay as violations (Scheduling). The app decides whether to reschedule everything after loading
- An issue has a severity (error or warning), a kind, a text, and the ID of a task or a dependency

### Save format versions and the modified flag

- `version` is the version of the save format. Older versions are migrated step by step to the current one when read. Saving always writes the current version. Version 2 (1.2.0) adds deadlines, version 3 (1.5.0) constraints and as soon as possible, and version 4 (2.0.0) times, calendars, units and the parents of resources. The dates of versions 1 to 3 get the start and the end of the working time of their days by the calendar of the task (Tasks in Model), the `calendar` of a version 3 file becomes the only calendar, and the `resources` of tasks are read as assignments at 100% (`assignments` wins when both are there). Older versions are read as they are. A gantt refuses a newer version, so an older gantt never drops the fields of a newer format silently. The app versions the contents of data in its data type
- `IsModified` tells whether the contents have changed since `MarkSaved` was last called. `Load` and `MarkSaved` clear it, and so does undoing back to the contents at the time of saving. Changes that are not recorded (`Skip`) set it too

### Sanitizing

- Loaded JSON is treated as untrusted
- Names, notes, resource names and tooltips are always drawn as text, never parsed as HTML

### SVG export

- `ExportSvgAsync` of the view returns the table and the timeline as one SVG. The table is drawn as SVG text
- The rows are all the rows shown with the current expanded and collapsed groups and the filter (without the virtualization that draws only what is visible). The empty row is left out, and only when there is one. In the resource view, the resource rows are exported with their heights, names, colors, expand marks, the red names of overallocation (judged over the exported days) and the load cells. The table has only the shown columns. Whether to include the table, and the time range (the range of all the tasks, or the visible range), can be chosen (by default the table is included, with the range of all the tasks)
- The range of all the tasks goes from the day before the first task, baseline or deadline to the day that holds the right end of the bar labels, baselines and deadlines. The visible range is the days visible on the screen. Both are kept inside the time range (Timeline)
- Whether the table is included does not depend on the current layout (table only, timeline only). Template columns become empty cells. Header tier text cut off by the left edge of the range moves to that edge when there is room for it, and the label of a period starts at that edge
- Without tasks, nothing is returned (no content and no reason)
- When the picture would be wider than 1,000,000 px, or would draw more than 100,000 time cells (header cells, the load cells drawn on each resource row and the days on which the calendar of a row differs from the project calendar), nothing is drawn and the reason (`TooLarge`) is returned. PNG and JPEG export check it too
- The width of a day is the current zoom. The header, the shading of non-working days, the today and status date lines, markers and periods, the dependency lines, the stripes and the delay marks of late tasks, the progress line, the baseline while it is shown, and deadlines are included. The grid lines, the today line and the column lines of the table follow the parameters of the view. Selection frames, handles, preview lines, tooltips and off-screen indicators are left out
- The background is the background color by default, and can be transparent. Colors follow the current light or dark mode
- The colors, strokes and text formats that CSS variables and classes decide are written to the attributes as computed values, so the SVG looks the same without CSS and in apps such as Word. Colors are written in hex with their alpha as the opacity, text is placed on the alphabetic baseline, the stripes of late tasks and the dashed slack lines are drawn as lines clipped to their shapes, and circles are split into progress and delay with rectangular clips
- Fonts are written by name only by default. When chosen, the fonts used among those the page loaded with `@font-face` are embedded as data URLs. The language of the page (the nearest `lang` around the view) is written as `xml:lang` of the root, because the browser picks generic fonts such as `sans-serif` by the language

### PNG and JPEG export

- `ExportImageAsync` of the view takes the format (PNG or JPEG), the scale (default 1) and the background, draws the exported SVG on a canvas of the browser, and returns the image. Fonts are always embedded. A scale that is not a finite number above 0 counts as 1, and a quality that is not from 0 to 1 counts as 0.92
- JPEG cannot be transparent, so the background is filled with the background color. The quality can be chosen (default 0.92)
- When the image would be larger than the canvas limits of the browser, nothing is exported and the reason (`TooLarge`) is returned
- The results of export go from JS to C# as streams, and to the app as streams

Reading and writing the MS Project format (MSPDI), PDF and printing are added later, when needed. The app builds CSV and Excel export from the model (cells go back and forth with Excel through the paste in Table input).

## ⚡ Performance

### Drawing only what is visible

- The table and the timeline draw only the visible rows, extended by the height of the view above and below. The drawn rows are aligned to blocks of 16 rows, and unchanged blocks are not drawn again. Rows have the same height, so their positions are computed (the higher rows of the resource view add up from a list of the higher rows)
- The timeline draws only the visible time range, extended by the width of the view to the left and to the right (header text, grid lines, the shading of non-working days, the today and status date lines, markers and periods). The shading of non-working days is drawn as one element
- Bars are drawn only when they are in the drawn rows and they or their deadlines reach into the drawn time range, and baselines the same way. Dependency lines are drawn only when they cross the drawn area (even with both ends outside it)
- When scrolling goes beyond the drawn area, and when zooming stops, the area is computed again and the missing parts are drawn (as the culling of MusselDiagram)
- Export draws everything, without virtualization (Saving and export)

### Fewer renders and less data

- Only the rows and bars of changed tasks, and their dependency lines, are drawn again. After a write, the contents of the rows, bars and lines that depend on nothing changed are kept, not made again. CSS draws the looks of selection, hover and handles, without drawing again
- During a drag, only JS draws, and C# is not called (Dragging bars)
- From C# to JS, only changed tasks and dependencies are sent, and the calendars only when they change (the project calendar, and the calendars of the rows that differ from it)
- Loading computes no pushes. Violations are counted when they are queried (Scheduling)
- Rendering finds the violations of the visible rows only, and the next snapshot takes over those of the tasks that a write does not affect. All the violations are counted when `Violations` is read

### Targets

- Speed is judged by whether the p95 of the drawing time of a frame is 16 ms or less (the rule of the Mussel family)
- With 1,000 tasks and 2,000 dependencies, dragging, scrolling and zooming meet this target. 10,000 tasks can be loaded, scrolled and edited
- The work of one commit depends on what it changes, not on the number of tasks. Pushes and roll-ups follow only the changed chains, and the tree, the order of the rows and lines, the violations and the colors are taken over from the snapshot before. While the critical path or the slack is shown, the slack follows only the changed chains too, and is counted again for every task when the finish of the project moves. Only the lists `Tasks`, `Dependencies` and `Resources` are copied as a whole
- Publishing with AOT is recommended when WebAssembly is used with large schedules (10,000 tasks) or large screens

The p95 of the frame time, measured on the large schedule of the Example at 1280×800:

| | Server | WebAssembly (published) |
|---|---|---|
| Wheel scrolling, 1,000 / 10,000 tasks | 2.7 / 2.7 ms | 2.7 / 2.9 ms |
| Fast scrolling, 1,000 / 10,000 tasks | 3.2 / 2.8 ms | 2.8 / 2.7 ms |
| Zooming, 1,000 / 10,000 tasks | 12.1 / 12.0 ms | 12.5 / 12.1 ms |
| Dragging a bar, 1,000 / 10,000 tasks | 1.9 / 1.9 ms | 1.9 / 1.9 ms |

The resource view and the hour precision (720 px a day) take the same time as the task view, measured side by side with 1,000 tasks.

The longest work of the browser's main thread in the frame of a write, median / p95, with 10,000 tasks:

| | Server | WebAssembly (published) | WebAssembly (published with AOT) |
|---|---|---|---|
| Releasing a dragged bar | 4 / 5 ms | 20 / 25 ms | 9 / 13 ms |
| Undoing it | 3 / 3 ms | 19 / 24 ms | 7 / 9 ms |
| Committing a cell | 3 / 3 ms | 12 / 17 ms | 6 / 8 ms |
| Adding a row | 7 / 11 ms | 29 / 37 ms | 13 / 17 ms |
| Indenting a task | 7 / 11 ms | 22 / 49 ms | 12 / 21 ms |

With Server, the frames of the browser do not wait for the write. WebAssembly takes the same time with 1,000 and 20,000 tasks. A write that pushes many tasks takes time in proportion to them: without AOT, moving a task near the start, which pushes almost all the others, takes about 70 ms with 1,000 tasks and 380 ms with 10,000 tasks. The times are the same while the critical path is shown, unless the finish of the project moves (about 110 ms with 1,000 tasks and 750 ms with 10,000 tasks).

The app shows any indicator during long operations (while a call is awaited, for example).

## 🌐 Languages

The code of the core, the component and JS knows no language. A language is data of one shape, registered in `Cultures` of the options, and it also reaches the browser as data (as in MusselSheet and MusselDiagram). English and Japanese are built in and need no registration. Japanese uses only the public API and is a model for other languages.

| Follows | What |
|---|---|
| `Culture` of the view (`CurrentCulture` by default) | Date and time formats, reading dates and times, header formats, list separators, unit texts |
| `CurrentUICulture` | Texts (the display names of commands, column headers, the name of the total row, reasons, issues, violation texts, delay texts, the baseline, deadline and constraint lines of tooltips, the names of constraint types and modes, the lines and buttons of the change preview, and the items of dialogs and menus) |

- Items are looked up from the culture to its parents (`ja-JP`, `ja`, the empty name). Items not set and empty items do not count, and items found nowhere are English
- Reasons, issues and violations have a kind and arguments, and their texts are format strings filled with the arguments (as in MusselDiagram)
- The app adds languages in the same form, and can replace the built-in texts

### What every language shares

- The dependency types are abbreviated FS, SS, FF and SF. Local words (such as `終了-開始` in Japanese) are not read
- For the units of durations and lags, the unit texts of the language are read, and `d` (working days), `ed` (calendar days), `h` (working hours) and `m` (working minutes) in every language
- Times are `H:mm` on 24 hours in every language
- For constraint types, the names of the language are read, and the English names and the abbreviations (`SNET`, `SNLT`, `FNET`, `FNLT`, `MSO`, `MFO`) in every language
- The `%` of progress. The shared rules for reading text, such as reading full-width ASCII as half-width, are the same as in MusselSheet
- Date values are always Gregorian. The save format does not depend on the language (Saving and export)

### What a language brings

| Item | Use | Japanese |
|---|---|---|
| Texts | The display names of commands, column headers, the name of the total row, reasons, issues, violation texts, delay texts, the baseline, deadline and constraint lines of tooltips, the names of constraint types and modes, the lines and buttons of the change preview, and the items of dialogs and menus | Japanese texts |
| Unit texts | Showing and reading durations and lags | `日` for working days, `暦日` for calendar days, `時間` for working hours, `分` for working minutes |
| List separators | Showing and reading the lists of predecessors and resources | `,` for showing; `,`, `、` and `;` for reading |
| Date format with the day of the week | The start and finish in the table | The form `2026/11/28(土)` (the short date of the culture followed by the day of the week) |
| Header formats | Year, month, week, day, quarter, hour, minute | The forms `2026年`, `11月`, `48週 11/23`, `28`, `第1四半期`, `9` and `15` |
| Date and time format | The start and finish in the hour precision | The date with the day of the week, a space and the time (`2026/11/28(土) 9:00`) |
| Yes and No | The ignore resource calendars column | `はい` and `いいえ` |
| The name of the unassigned row | The resource view | `割り当てられていないタスク` |
| Reading dates | The date cells of the table | The date forms, eras, the text of an era's first year and the character readings (`DateForms`, `Eras`, `EraFirstYear`, `Readings`, `DateReadings`, in the same shape as the language data of MusselSheet). The same as Japanese of MusselSheet (7 forms, Meiji to Reiwa, `元`, `ー` read as `-` and `・` as `/`) |

- In English, a date with the day of the week puts the abbreviated day first (the form `Sat 11/28/2026`, with the short date of the culture)
- The month and day format (in the header and labels) is made from the short date format of the culture without the year
- The first day of the week is a parameter of the view, whatever the language (Timeline)

Right-to-left languages and headers in non-Gregorian calendars are added later, when needed.

## ♿ Accessibility

The keyboard and screen readers work through the table. The timeline shows the same contents as the table in pictures, and is hidden from screen readers.

### Keyboard only

- Moving between and typing into the cells of the table changes every field: name, dates, duration, predecessors, resources, progress and so on (Table input)
- Inserting, deleting, indenting, moving up and down, linking, unlinking, expanding and collapsing, and moving the selected tasks use the command keys (Selection, commands and keys)
- Bars and lines take no focus. Dependencies are created and edited in the predecessor column of the table
- The change preview takes the focus on Confirm when it shows. Enter confirms, Esc cancels, and Tab moves between the buttons (Commit and validation)
- The focus shows as the frame of the active cell of the table and the frame of the selected bar
- No key places a drag source. The app adds the same tasks with its own buttons through the API

### ARIA and screen readers

| Element | ARIA |
|---|---|
| Table | `treegrid`. `aria-rowcount` and `aria-colcount` count the header and the rows that are not drawn, and do not count hidden columns |
| Row | `row`, with `aria-rowindex` (from 1, counting the header), `aria-level`, `aria-setsize` and `aria-posinset`. Group rows have `aria-expanded`. Resource rows of the resource view have `aria-level`, and `aria-expanded` when they have rows under them |
| Header | `columnheader`, `aria-colindex` |
| Cell | `gridcell`, `aria-colindex`. `aria-readonly` when input-disabled. `aria-invalid` on a date with a violation and on a missed deadline (the reason is the tooltip `title`, read as the description). The progress cell of a late task has the delay as its `title`, and when the progress column is hidden, the name cell has it as `aria-description`. The automatic or manual cell shows only the manual mark, so its `aria-label` holds the name |
| Input element, menu, list | As in MusselSheet (the input element is outside the grid, and its name is "Cell input"; `menu`, `menuitem`, `listbox`, `option`) |
| Timeline | `aria-hidden` |
| Change preview | `group` with two buttons. Its lines are read out when it shows and when they change |
| Live region | `status` (`aria-live="polite"`) |

- After a commit is accepted, the number of pushed tasks is read out. On rejection, the reason is read out. Nothing else is read before the answer (the reasons a target cannot be linked during a drag are not read)
- The texts read out are in Languages

### Not by color alone

- Violations show not only as red lines but also as the underline in the table and the text of the tooltip. Manual tasks are told apart by their dashed frames, and groups by their frames
- Delays show not only by color but by the diagonal stripes, the "!" of the table and the text of the tooltip
- Missed deadlines show not only by the red triangle but by the underline of the table and the text of the tooltip
- Overallocated cells show their percentage as well as red, and the tooltip has the hours
- Constraint marks show the side they keep by their shape, and a violated one shows by the underline of the table and the text of the tooltip too. In the change preview, the moved tasks keep their old faded shapes, and the changed cells are bold as well as underlined
- The completed part and the rest differ in the lightness of the same color
- Groups and resources also show in the indentation of the names and in the resources column of the table

### Forced colors

- In forced colors, such as the high contrast of Windows, the fills, lines and texts of the chart use the four system colors Canvas, CanvasText, GrayText and Highlight. The colors of tasks and resources, and colors set through classes, are not shown, and shapes tell the meanings apart
- The rest of a bar is a frame and the completed part is filled. Delays are stripes, groups have frames, manual tasks dashed frames, violations thick frames and dotted dependency lines, and critical tasks lines under the bars and thick dependency lines. Date markers are dashed lines, and periods have dashed lines at their start and end instead of a fill, with CanvasText labels in Canvas text like the status date label. The baseline is a GrayText bar, and a deadline a CanvasText dashed line with a framed triangle, filled when missed. Constraint marks are CanvasText, 3 thick when violated, and the frames of the moved tasks in the change preview Highlight. Non-working days and grid lines are GrayText, and selected bars and lines Highlight
- Selected rows and cell ranges of the table, the focus of menus and lists, and the selected day of the date popup have a Highlight background with HighlightText text

Putting the focus on bars and lines, and moving it to and from the table, is added later, when needed.
