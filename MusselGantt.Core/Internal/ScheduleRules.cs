namespace MusselGantt.Internal;

internal static class ScheduleRules
{
    private const double Tolerance = 1e-9;

    public static GanttScheduleStatus OnSchedule { get; } = new(GanttScheduleState.OnSchedule, 0, 0);

    public static double Duration(WorkCalendar work, GanttTask task) => task.Kind == GanttTaskKind.Milestone ? 0 : work.Days(task.Start, task.Finish);

    public static GanttScheduleStatus Schedule(WorkCalendar work, DateTime start, DateTime finish, double duration, bool milestone, int progress, DateTime asOf)
    {
        int expected;
        int ceiling;
        var finished = work.Compare(finish, asOf) <= 0;
        if (duration > 0)
        {
            var ratio = 100 * Math.Clamp(work.Days(start, asOf), 0, duration) / duration;
            expected = (int)Math.Floor(ratio + Tolerance);
            ceiling = (int)Math.Ceiling(ratio - Tolerance);
        }
        else
        {
            expected = finished ? 100 : 0;
            ceiling = expected;
        }

        if ((progress >= expected) && (progress <= ceiling))
        {
            return new GanttScheduleStatus(GanttScheduleState.OnSchedule, expected, 0);
        }

        var point = milestone ? 0 : duration * progress / 100;
        var now = work.Days(start, asOf);
        if (progress > ceiling)
        {
            return new GanttScheduleStatus(GanttScheduleState.Ahead, expected, Round(Math.Max(0, point - now)));
        }

        var reason = (finished, progress) switch
        {
            (true, _) => GanttLateReason.Finish,
            (_, 0) => GanttLateReason.Start,
            _ => GanttLateReason.Progress
        };
        return new GanttScheduleStatus(GanttScheduleState.Late, expected, Round(Math.Max(0, now - point)), reason);
    }

    public static (GanttTaskEnd End, DateTime Bound) Bound(WorkCalendar lagWork, WorkCalendar work, GanttDependency dependency, GanttTask predecessor, GanttTask successor)
    {
        var anchor = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish ? predecessor.Finish : predecessor.Start;
        var milestone = successor.Kind == GanttTaskKind.Milestone;
        var end = Target(dependency.Type, milestone);
        var side = SideOf(end, milestone);
        var bound = Advance(lagWork, anchor, dependency.Lag, side);
        return (end, ReferenceEquals(lagWork, work) ? bound : work.Snap(bound, side));
    }

    public static GanttTaskEnd Target(GanttDependencyType type, bool successorMilestone) =>
        successorMilestone || (type is GanttDependencyType.FinishToStart or GanttDependencyType.StartToStart) ? GanttTaskEnd.Start : GanttTaskEnd.Finish;

    public static TimeSide SideOf(GanttTaskEnd end, bool milestone) => milestone ? TimeSide.Point : end == GanttTaskEnd.Start ? TimeSide.Start : TimeSide.Finish;

    public static DateTime Advance(WorkCalendar work, DateTime anchor, GanttLag lag, TimeSide side) => lag.Unit switch
    {
        GanttLagUnit.CalendarDays => work.AddElapsed(anchor, lag.Value, side),
        GanttLagUnit.WorkingHours or GanttLagUnit.WorkingMinutes => work.AddTime(anchor, Dates.TicksOf(lag), side),
        _ => work.AddDays(anchor, lag.Value, side)
    };

    public static (DateTime Start, DateTime Finish) MoveTo(WorkCalendar work, GanttTask task, DateTime start)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return (start, start);
        }

        var duration = work.Days(task.Start, task.Finish);
        return duration > 0
            ? (start, FinishFrom(work, start, duration))
            : (start, Dates.Add(start, task.Finish - task.Start));
    }

    public static DateTime FinishFrom(WorkCalendar work, DateTime start, double duration)
    {
        var finish = work.AddDays(start, duration, TimeSide.Finish);
        return finish < start ? start : finish;
    }

    public static DateTime? EarliestStart(WorkCalendar work, GanttTask task, DateTime? startBound, DateTime? finishBound)
    {
        if ((finishBound is not { } bound) || (task.Kind == GanttTaskKind.Milestone))
        {
            return Max(startBound, finishBound);
        }

        return Max(startBound, StartFor(work, task, bound));
    }

    public static DateTime StartFor(WorkCalendar work, GanttTask task, DateTime finish)
    {
        if (task.Kind == GanttTaskKind.Milestone)
        {
            return finish;
        }

        var duration = work.Days(task.Start, task.Finish);
        if (!(duration > 0))
        {
            return Dates.Add(finish, task.Start - task.Finish);
        }

        var start = work.AddDays(finish, -duration, TimeSide.Start);
        return start > finish ? finish : start;
    }

    public static DateTime? Max(DateTime? x, DateTime? y)
    {
        if (x is not { } first)
        {
            return y;
        }

        if (y is not { } second)
        {
            return x;
        }

        return first > second ? first : second;
    }

    private static double Round(double days) => Math.Round(days, 9);
}
