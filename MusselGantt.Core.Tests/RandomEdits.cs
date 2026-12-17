namespace MusselGantt;

using MusselGantt.Internal;

internal sealed class RandomEdits(int seed)
{
    private static readonly DateOnly[] Days = [.. new[] { 2, 3, 4, 5, 6, 9, 10, 11, 12, 13, 16, 17, 18, 19, 20 }.Select(static x => new DateOnly(2026, 11, x))];

    private static readonly GanttDependencyType[] Types = [GanttDependencyType.FinishToStart, GanttDependencyType.FinishToStart, GanttDependencyType.StartToStart, GanttDependencyType.FinishToFinish, GanttDependencyType.StartToFinish];

    private static readonly GanttLagUnit[] Units = [GanttLagUnit.WorkingDays, GanttLagUnit.CalendarDays, GanttLagUnit.WorkingHours, GanttLagUnit.WorkingMinutes];

    private static readonly GanttCalendar[] Calendars =
    [
        new() { Id = "project", Name = "Project" },
        new() { Id = "short", Name = "Short", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] },
        new() { Id = "all", Name = "All", WorkingTimes = [new(TimeSpan.Zero, TimeSpan.FromHours(24))], WeekDays = [] },
        new() { Id = "off", Name = "Off", BaseCalendarId = "project", Days = [new() { Date = Days[3], Kind = GanttDayKind.NonWorking }, new() { Date = Days[8], Kind = GanttDayKind.NonWorking }, new() { Date = Days[4].AddDays(1), Kind = GanttDayKind.Working }] }
    ];

    private ulong state = (ulong)seed;

    private int created;

    public int Next(int bound)
    {
        state = (state * 6364136223846793005UL) + 1442695040888963407UL;
        return (int)((state >> 33) % (ulong)bound);
    }

    public T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];

    public Gantt CreateGantt(int size = 24)
    {
        var gantt = new Gantt();
        gantt.SetCalendars(Calendars, "project");
        for (var i = 0; i < 4; i++)
        {
            gantt.Add(new GanttResource { Id = $"r{i}", Name = $"r{i}", ParentId = i == 3 ? "r0" : null, CalendarId = i == 1 ? "short" : null });
        }

        while (gantt.Snapshot.Tasks.Length < size)
        {
            Try(() => gantt.Add(CreateTask(gantt.Snapshot)));
        }

        for (var i = 0; i < size * 5 / 3; i++)
        {
            Try(() => gantt.Connect(CreateLink(gantt.Snapshot)));
        }

        gantt.Reschedule();
        gantt.ClearHistory();
        return gantt;
    }

    public (string Name, Action<SnapshotEditor> Run) Create(GanttSnapshot source)
    {
        var ids = source.Tasks.Select(static x => x.Id).ToArray();
        if (ids.Length < 8)
        {
            var missing = CreateTask(source);
            return ($"add {missing.Id}", editor => editor.AddTask(missing, null));
        }

        var id = Pick(ids);
        var other = Pick(ids);
        var third = Pick(ids);
        var day = Pick(Days);
        var amount = Next(1000);
        var parentId = amount % 3 == 0 ? null : other;
        var siblings = parentId is null ? source.TopLevel : source.GetChildren(parentId);
        var beforeId = (amount % 2 == 0) && !siblings.IsEmpty ? siblings[amount % siblings.Length].Id : null;
        var task = source.Find(id)!;
        var link = CreateLink(source);
        var dependency = source.Dependencies.IsEmpty ? null : source.Dependencies[amount % source.Dependencies.Length];
        var resourceId = source.Resources.IsEmpty ? "none" : source.Resources[amount % source.Resources.Length].Id;
        var added = CreateTask(source);
        return Next(30) switch
        {
            0 or 1 or 2 => ($"add {added.Id} under {added.ParentId}", editor => editor.AddTask(added, null)),
            3 => ($"add {added.Id} under {parentId} before {beforeId}", editor => editor.AddTask(added with { ParentId = parentId }, beforeId)),
            4 => ($"delete {id}", editor => editor.DeleteTasks([id])),
            5 when amount % 3 == 0 => ($"delete {id}, {other} and {third}", editor => editor.DeleteTasks([id, other, third])),
            5 or 6 or 7 => ($"move {id} under {parentId} before {beforeId}", editor => editor.MoveTask(id, parentId, beforeId)),
            8 when amount % 8 < 4 => ($"move {id} under {parentId} and {third} under {other}", editor => editor.MoveTasks([(id, parentId, null), (third, other, null)])),
            8 => ($"move {id} and {third} under {parentId} before {beforeId}", editor => editor.MoveTasks([id, third], parentId, beforeId)),
            9 => ($"indent {id}", editor => editor.Indent(id)),
            10 => ($"outdent {id}", editor => editor.Outdent(id)),
            11 => ($"move {id} {(amount % 2 == 0 ? "up" : "down")}", editor => Nudge(editor, id, amount % 2 == 0)),
            12 => ($"start {id} on {day}", editor => editor.SetStart(id, S(day))),
            13 => ($"finish {id} on {day}", editor => editor.SetFinish(id, F(day))),
            14 => ($"duration {id} {amount % 5}", editor => editor.SetDuration(id, amount % 5)),
            15 => ($"working time {id} {amount % 30} h", editor => editor.SetWorkingTime(id, TimeSpan.FromHours(amount % 30))),
            16 => ($"shift {id} {(amount % 5) - 2}", editor => editor.Shift(id, (amount % 5) - 2)),
            17 or 18 => ($"progress {id} {(amount % 4) * 33}", editor => editor.SetProgress(id, (amount % 4) * 33)),
            19 or 20 => Replace(task, amount, resourceId, day),
            21 or 22 or 23 => ($"connect {link.PredecessorId} to {link.SuccessorId} by {link.Type}", editor => editor.AddDependency(link)),
            24 when dependency is not null => ($"disconnect {dependency.Key}", editor => editor.RemoveDependency(dependency.Key)),
            25 when dependency is not null => ($"replace {dependency.Key} by {link.Type} {link.Lag}", editor => editor.ReplaceDependency(dependency with { Type = link.Type, Lag = link.Lag })),
            26 => ($"predecessors of {id}: {other} and {third}", editor => editor.SetPredecessors(id, [new() { PredecessorId = other, SuccessorId = id }, new() { PredecessorId = third, SuccessorId = id, Type = link.Type }])),
            27 => ChangeResources(source, resourceId, amount),
            28 => ChangeCalendars(source, amount, day),
            _ => ("reschedule", static editor => editor.Reschedule())
        };
    }

    public static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (GanttException)
        {
            return false;
        }
    }

    private static DateTime S(DateOnly date) => date.ToDateTime(new TimeOnly(8, 0));

    private static DateTime F(DateOnly date) => date.ToDateTime(new TimeOnly(17, 0));

    private static void Nudge(SnapshotEditor editor, string id, bool up)
    {
        if (up)
        {
            editor.MoveUp(id);
        }
        else
        {
            editor.MoveDown(id);
        }
    }

    private static (string Name, Action<SnapshotEditor> Run) Replace(GanttTask task, int amount, string resourceId, DateOnly day)
    {
        var updated = (amount % 10) switch
        {
            0 => task with { Name = $"name {amount}" },
            1 => task with { Mode = (GanttTaskMode)(amount % 3) },
            2 => task with { Constraint = amount % 4 == 0 ? null : new GanttConstraint((GanttConstraintType)(amount % 6), S(day)) },
            3 => task with { CalendarId = (amount % 5) switch { 0 => null, 1 => "short", 2 => "all", 3 => "off", _ => "project" } },
            4 => task with { Assignments = amount % 3 == 0 ? [] : [new(resourceId, 50 + ((amount % 2) * 50))] },
            5 => task with { IgnoreResourceCalendars = !task.IgnoreResourceCalendars },
            6 => task with { Deadline = amount % 2 == 0 ? null : F(day), Notes = $"notes {amount}" },
            7 => task with { Color = amount % 2 == 0 ? null : "#123456", Data = null },
            8 => task with { Kind = GanttTaskKind.Milestone, Finish = task.Start },
            _ => task with { Start = S(day), Finish = F(day.AddDays(amount % 4)), Kind = GanttTaskKind.Task, Progress = (amount % 3) * 50 }
        };
        return ($"replace {task.Id} ({amount % 10})", editor => editor.ReplaceTask(updated));
    }

    private static (string Name, Action<SnapshotEditor> Run) ChangeResources(GanttSnapshot source, string resourceId, int amount)
    {
        var resource = source.FindResource(resourceId);
        var parentId = source.Resources.IsEmpty ? null : source.Resources[^1].Id;
        return (amount % 5) switch
        {
            0 when resource is not null => ($"delete the resource {resourceId}", editor => editor.DeleteResources([resourceId])),
            1 when resource is not null => ($"calendar of the resource {resourceId}", editor => editor.ReplaceResource(resource with { CalendarId = amount % 2 == 0 ? null : "short" })),
            2 when resource is not null => ($"parent of the resource {resourceId}", editor => editor.ReplaceResource(resource with { ParentId = parentId })),
            _ => ($"add the resource r{amount % 7}", editor => editor.AddResource(new GanttResource { Id = $"r{amount % 7}", Name = $"r{amount}", CalendarId = amount % 2 == 0 ? "off" : null }, resource?.Id))
        };
    }

    private static (string Name, Action<SnapshotEditor> Run) ChangeCalendars(GanttSnapshot source, int amount, DateOnly day) => (amount % 4) switch
    {
        0 => ("status date", editor => editor.SetStatusDate(amount % 3 == 0 ? null : F(day))),
        1 => ("calendars", editor => editor.SetCalendars(Calendars.Where(x => (x.Id is "project") || (amount % 3 != 0) || (x.Id is "all")), "project")),
        2 => ("every calendar", editor => editor.SetCalendars(Calendars, amount % 3 == 0 ? "all" : "project")),
        _ => ($"day off on {day}", editor => editor.SetCalendar(source.Calendar with { Days = [new GanttCalendarDay { Date = day, Kind = GanttDayKind.NonWorking }] }))
    };

    private GanttTask CreateTask(GanttSnapshot source)
    {
        var id = $"t{created++ % 60}";
        while (source.Contains(id))
        {
            id = $"t{created++}";
        }

        var first = Next(Days.Length);
        var last = Math.Min(Days.Length - 1, first + Next(3));
        var parentId = source.Tasks.IsEmpty || (Next(4) == 0) ? null : source.Tasks[Next(source.Tasks.Length)].Id;
        var milestone = Next(10) == 0;
        return new GanttTask
        {
            Id = id,
            Name = id,
            Kind = milestone ? GanttTaskKind.Milestone : GanttTaskKind.Task,
            Start = milestone ? F(Days[first]) : S(Days[first]),
            Finish = F(Days[milestone ? first : last]),
            ParentId = parentId,
            Mode = Next(6) switch { 0 => GanttTaskMode.Manual, 1 => GanttTaskMode.AsSoonAsPossible, _ => GanttTaskMode.Auto },
            Progress = Next(4) == 0 ? 50 : 0,
            CalendarId = Next(6) == 0 ? source.Calendars[Next(source.Calendars.Length)].Id : null,
            Assignments = (Next(3) == 0) && !source.Resources.IsEmpty ? [new(source.Resources[Next(source.Resources.Length)].Id)] : []
        };
    }

    private GanttDependency CreateLink(GanttSnapshot source) =>
        new()
        {
            PredecessorId = source.Tasks[Next(source.Tasks.Length)].Id,
            SuccessorId = source.Tasks[Next(source.Tasks.Length)].Id,
            Type = Pick(Types),
            Lag = new GanttLag(Next(3) == 0 ? Next(4) - 1 : 0, Pick(Units))
        };
}
