namespace MusselGantt.Internal;

using System.Globalization;

internal readonly record struct TimeAxis(DateOnly Origin, int DayCount, double DayWidth)
{
    public double Width => DayCount * DayWidth;

    public int DayOf(DateOnly date) => date.DayNumber - Origin.DayNumber;

    public double X(DateOnly date) => DayOf(date) * DayWidth;

    public double X(DateTime time) => (time.Ticks - (Origin.DayNumber * TimeSpan.TicksPerDay)) / (double)TimeSpan.TicksPerDay * DayWidth;

    public double XEnd(DateOnly date) => (DayOf(date) + 1) * DayWidth;

    public DateOnly DateAt(int day) => DateOnly.FromDayNumber(Math.Clamp(Origin.DayNumber + day, 0, DateOnly.MaxValue.DayNumber));
}

internal readonly record struct TimePlace(TimeAxis Axis, bool Hourly)
{
    public static long Minutes(DateTime time) => time.Ticks / TimeSpan.TicksPerMinute;

    public double Start(DateTime time, bool end = false) => Hourly ? Axis.X(time) : Axis.X(Dates.Day(time, end));

    public double Finish(DateTime start, DateTime finish) => Hourly ? Axis.X(finish) : Axis.XEnd(Dates.FinishDay(start, finish));

    public double End(DateTime time) => Hourly ? Axis.X(time) : Axis.XEnd(Dates.EndDay(time));

    public double Point(DateTime time, bool end = false) => Hourly ? Axis.X(time) : Axis.X(Dates.Day(time, end)) + (Axis.DayWidth / 2);

    public double Point(GanttTask task) => Point(task.Start, task.Kind == GanttTaskKind.Milestone);

    public long StartValue(DateTime time) => Hourly ? Minutes(time) : Dates.Day(time).DayNumber;

    public long StartValue(GanttTask task) => Hourly ? Minutes(task.Start) : Dates.StartDay(task).DayNumber;

    public long FinishValue(DateTime start, DateTime finish) => Hourly ? Minutes(finish) : Dates.FinishDay(start, finish).DayNumber;

    public long FinishValue(GanttTask task) => Hourly ? Minutes(task.Finish) : Dates.FinishDay(task).DayNumber;

    public bool SameSlot(DateTime start, DateTime finish) => Hourly ? start == finish : Dates.Day(start) == Dates.FinishDay(start, finish);
}

internal static class Geometry
{
    public const double LineOut = 12;

    public const double BarHeight = 0.6;

    public const double DeadlineHalf = 4;

    public const double ConstraintTick = 4;

    public const double ConstraintInset = 3;

    public static double MarkHalf(double rowHeight, double barHeight) => rowHeight * barHeight / 2;

    public static bool MarkerShown(GanttMarker marker, DateOnly first, DateOnly last)
    {
        var finish = marker.Finish ?? marker.Start;
        return (finish >= marker.Start) && (Dates.FinishDay(marker.Start, finish) >= first) && (Dates.Day(marker.Start) <= last);
    }

    public static string? MarkerStyle(GanttMarker marker) =>
        (marker.Color is { } color) && ColorValues.IsColor(color) ? $"--mussel-gantt-mark:{color}" : null;

    public static double DoneRight(WorkCalendar work, GanttTask task, double duration, double left, double right, TimePlace place) =>
        DoneRight(work, task.Start, task.Progress, duration, left, right, place);

    public static double DoneRight(WorkCalendar work, DateTime start, int progress, double duration, double left, double right, TimePlace place)
    {
        if (progress <= 0)
        {
            return left;
        }

        if (progress >= 100)
        {
            return right;
        }

        if (duration <= 0)
        {
            return left + ((right - left) * progress / 100);
        }

        var done = work.Days(start) + (duration * progress / 100);
        var fraction = done - Math.Floor(done);
        var time = work.AtDays(done, TimeSide.Finish);
        var axis = place.Axis;
        var edge = place.Hourly ? axis.X(time) : fraction < 1e-9 ? axis.XEnd(Dates.EndDay(time)) : axis.X(Dates.Day(time)) + (fraction * axis.DayWidth);
        return Math.Clamp(edge, left, right);
    }

    public static string Route(double x1, double y1, bool exitRight, double x2, double y2, bool enterLeft, double rowHeight)
    {
        var exit = exitRight ? x1 + LineOut : x1 - LineOut;
        var entry = enterLeft ? x2 - LineOut : x2 + LineOut;
        double? middle = (exitRight, enterLeft) switch
        {
            (true, true) => exit <= entry ? exit : null,
            (true, false) => Math.Max(exit, entry),
            (false, true) => Math.Min(exit, entry),
            _ => entry <= exit ? exit : null
        };
        if (middle is { } x)
        {
            return $"M{Svg.Number(x1)} {Svg.Number(y1)}H{Svg.Number(x)}V{Svg.Number(y2)}H{Svg.Number(x2)}";
        }

        var boundary = y2 > y1 ? y2 - (rowHeight / 2) : y2 + (rowHeight / 2);
        return $"M{Svg.Number(x1)} {Svg.Number(y1)}H{Svg.Number(exit)}V{Svg.Number(boundary)}H{Svg.Number(entry)}V{Svg.Number(y2)}H{Svg.Number(x2)}";
    }
}

internal static class Svg
{
    public static string Number(double value)
    {
        var rounded = Math.Round(value, 2);
        if (Math.Abs(rounded) < 0.005)
        {
            return "0";
        }

        return Double.IsInteger(rounded) && (Math.Abs(rounded) < Int32.MaxValue)
            ? ((int)rounded).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString(CultureInfo.InvariantCulture);
    }
}
