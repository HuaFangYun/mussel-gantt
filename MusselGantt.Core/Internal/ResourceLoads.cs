namespace MusselGantt.Internal;

internal static class ResourceLoads
{
    public static GanttResourceLoad Of(GanttSnapshot snapshot, string resourceId, DateTime start, DateTime end)
    {
        if ((snapshot.FindResource(resourceId) is not { } resource) || (end <= start))
        {
            return default;
        }

        var members = new List<(GanttResource Resource, bool IsGroup, List<(int Row, int Units)> Tasks)>();
        Collect(snapshot, resource, members);
        Int128 work = 0;
        Int128 capacity = 0;
        var overallocated = false;
        for (var day = start.Date; day < end; day = new DateTime(Math.Min(day.Ticks + TimeSpan.TicksPerDay, DateTime.MaxValue.Ticks)))
        {
            var from = day < start ? start : day;
            var next = new DateTime(Math.Min(day.Ticks + TimeSpan.TicksPerDay, DateTime.MaxValue.Ticks));
            var to = next < end ? next : end;
            Int128 dayWork = 0;
            Int128 dayCapacity = 0;
            foreach (var (member, group, tasks) in members)
            {
                var memberWork = WorkOf(snapshot, tasks, from, to);
                dayWork += memberWork;
                if (group)
                {
                    continue;
                }

                var memberCapacity = (Int128)snapshot.CalendarIndex.Of(member.CalendarId).WorkingTime(from, to).Ticks * member.MaxUnits;
                dayCapacity += memberCapacity;
                overallocated |= memberWork > memberCapacity;
            }

            overallocated |= dayWork > dayCapacity;
            work += dayWork;
            capacity += dayCapacity;
        }

        return new GanttResourceLoad(ToTime(work), ToTime(capacity), overallocated);
    }

    private static void Collect(GanttSnapshot snapshot, GanttResource resource, List<(GanttResource Resource, bool IsGroup, List<(int Row, int Units)> Tasks)> members)
    {
        var stack = new Stack<GanttResource>();
        stack.Push(resource);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            var children = snapshot.GetChildResources(current.Id);
            members.Add((current, !children.IsEmpty, snapshot.AssignedRowsOf(current.Id)));
            for (var i = children.Length - 1; i >= 0; i--)
            {
                stack.Push(children[i]);
            }
        }
    }

    private static Int128 WorkOf(GanttSnapshot snapshot, List<(int Row, int Units)> tasks, DateTime from, DateTime to)
    {
        Int128 total = 0;
        foreach (var (row, units) in tasks)
        {
            var task = snapshot.Tasks[row];
            var start = task.Start > from ? task.Start : from;
            var finish = task.Finish < to ? task.Finish : to;
            if (start < finish)
            {
                total += (Int128)snapshot.WorkAt(row).WorkingTime(start, finish).Ticks * units;
            }
        }

        return total;
    }

    private static TimeSpan ToTime(Int128 value)
    {
        var ticks = value / 100;
        return new TimeSpan(ticks > TimeSpan.MaxValue.Ticks ? TimeSpan.MaxValue.Ticks : (long)ticks);
    }
}
