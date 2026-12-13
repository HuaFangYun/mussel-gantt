namespace MusselGantt;

using MusselGantt.Internal;

internal static class ViewTestData
{
    public static DateOnly Nov(int day) => new(2026, 11, day);

    public static int Stamp(IRenderedComponent<MusselGanttView> view) => Int32.Parse(view.Find(".mussel-gantt").GetAttribute("data-row-stamp")!, CultureInfo.InvariantCulture);

    public static DateTime S(DateOnly date) => date.ToDateTime(new TimeOnly(8, 0));

    public static DateTime F(DateOnly date) => date.ToDateTime(new TimeOnly(17, 0));

    public static DateTime At(DateOnly date, int hour, int minute = 0) => date.ToDateTime(new TimeOnly(hour, minute));

    public static GanttTask Task(string id, DateOnly start, DateOnly finish, string? parentId = null) =>
        new() { Id = id, Name = id, Start = S(start), Finish = F(finish), ParentId = parentId };

    public static GanttTask Milestone(string id, DateOnly date, string? parentId = null) =>
        new() { Id = id, Name = id, Kind = GanttTaskKind.Milestone, Start = F(date), Finish = F(date), ParentId = parentId };

    public static (DateOnly Start, DateOnly Finish) DatesOf(Gantt gantt, string id) => DaysOf(gantt, gantt.Find(id)!);

    public static (DateOnly Start, DateOnly Finish) DaysOf(Gantt gantt, GanttTask task)
    {
        var work = gantt.Snapshot.Work;
        var start = Dates.StartDay(task);
        var finish = Dates.FinishDay(task);
        Assert.True((task.Start == work.DayStart(start)) || (task.Start == work.DayEnd(start)), $"{task.Id} starts at {task.Start:O}.");
        Assert.True((task.Finish == work.DayEnd(finish)) || (task.Finish == task.Start), $"{task.Id} finishes at {task.Finish:O}.");
        return (start, finish);
    }

    public static GanttDependency Link(string from, string to, GanttDependencyType type = GanttDependencyType.FinishToStart) =>
        new() { PredecessorId = from, SuccessorId = to, Type = type };

    public static Gantt Create(IEnumerable<GanttTask> tasks, IEnumerable<GanttDependency>? links = null)
    {
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            foreach (var task in tasks)
            {
                gantt.Add(task);
            }

            foreach (var link in links ?? [])
            {
                gantt.Connect(link);
            }
        }

        gantt.ClearHistory();
        return gantt;
    }

    public static Gantt Sample() => Create(
        [
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(6), "g") with { Progress = 40 },
            Task("b", Nov(9), Nov(9), "g"),
            Milestone("m", Nov(10), "g"),
            Task("c", Nov(11), Nov(13))
        ],
        [Link("a", "b"), Link("b", "m")]);

    public static Gantt Many(int count) =>
        Create(Enumerable.Range(0, count).Select(static i => Task($"t{i}", Nov(2), Nov(3))));
}
