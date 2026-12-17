namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Runtime.CompilerServices;

internal enum TimeSide
{
    Start,
    Finish,
    Point
}

internal sealed class WorkCalendar
{
    private const long TicksPerMinute = TimeSpan.TicksPerMinute;

    private const int MinutesPerDay = 1440;

    private static readonly ConditionalWeakTable<GanttCalendar, WorkCalendar> Cache = new();

    private readonly DaySchedule[] weekdays = new DaySchedule[7];

    private readonly long[] blockDays = new long[8];

    private readonly long[] blockMinutes = new long[8];

    private readonly Dictionary<int, GanttCalendarDay> days = [];

    private readonly Dictionary<int, DaySchedule> exceptions = [];

    private readonly int[] exceptionDays;

    private readonly long[] dayChanges;

    private readonly long[] minuteChanges;

    private readonly DaySchedule nominal;

    private WorkCalendar(GanttCalendar calendar)
    {
        var standard = DaySchedule.Of(calendar.WorkingTimes);
        Array.Fill(weekdays, standard);
        foreach (var weekDay in calendar.WeekDays.IsDefault ? [] : calendar.WeekDays)
        {
            if (weekDay.Day is >= DayOfWeek.Sunday and <= DayOfWeek.Saturday)
            {
                weekdays[(int)weekDay.Day] = DaySchedule.Of(weekDay.WorkingTimes);
            }
        }

        nominal = standard.IsWorking ? standard : Array.Find(weekdays, static x => x.IsWorking) ?? DaySchedule.FullDay;
        for (var i = 0; i < 7; i++)
        {
            var schedule = weekdays[Dates.Weekday(i)];
            blockDays[i + 1] = blockDays[i] + (schedule.IsWorking ? 1 : 0);
            blockMinutes[i + 1] = blockMinutes[i] + schedule.Minutes;
        }

        var changes = new SortedDictionary<int, (int Days, long Minutes)>();
        foreach (var entry in calendar.Days.IsDefault ? [] : calendar.Days)
        {
            var number = entry.Date.DayNumber;
            if (!days.TryAdd(number, entry))
            {
                continue;
            }

            var rule = weekdays[Dates.Weekday(number)];
            var schedule = entry.Kind switch
            {
                GanttDayKind.NonWorking => DaySchedule.None,
                GanttDayKind.Working when !entry.WorkingTimes.IsDefaultOrEmpty => DaySchedule.Of(entry.WorkingTimes),
                GanttDayKind.Working => rule.IsWorking ? rule : nominal,
                _ => rule
            };
            if (!schedule.SameAs(rule))
            {
                exceptions[number] = schedule;
                changes[number] = ((schedule.IsWorking ? 1 : 0) - (rule.IsWorking ? 1 : 0), schedule.Minutes - rule.Minutes);
            }
        }

        exceptionDays = [.. changes.Keys];
        dayChanges = new long[exceptionDays.Length + 1];
        minuteChanges = new long[exceptionDays.Length + 1];
        var index = 0;
        foreach (var (dayChange, minuteChange) in changes.Values)
        {
            dayChanges[index + 1] = dayChanges[index] + dayChange;
            minuteChanges[index + 1] = minuteChanges[index] + minuteChange;
            index++;
        }
    }

    public static WorkCalendar For(GanttCalendar calendar) => Cache.GetValue(calendar, static x => new WorkCalendar(x));

    public bool SameSchedule(WorkCalendar other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (!nominal.SameAs(other.nominal) || !exceptionDays.AsSpan().SequenceEqual(other.exceptionDays))
        {
            return false;
        }

        for (var i = 0; i < weekdays.Length; i++)
        {
            if (!weekdays[i].SameAs(other.weekdays[i]))
            {
                return false;
            }
        }

        foreach (var day in exceptionDays)
        {
            if (!exceptions[day].SameAs(other.exceptions[day]))
            {
                return false;
            }
        }

        return true;
    }

    public bool IsWorking(DateOnly date) => ScheduleOf(date.DayNumber).IsWorking;

    public bool Covers(WorkCalendar other, DateOnly date)
    {
        var own = ScheduleOf(date.DayNumber).Bounds;
        var times = other.ScheduleOf(date.DayNumber).Bounds;
        var i = 0;
        for (var j = 0; j < times.Length; j += 2)
        {
            while ((i < own.Length) && (own[i + 1] <= times[j]))
            {
                i += 2;
            }

            if ((i == own.Length) || (own[i] > times[j]) || (own[i + 1] < times[j + 1]))
            {
                return false;
            }
        }

        return true;
    }

    public GanttCalendarDay? FindDay(DateOnly date) => days.GetValueOrDefault(date.DayNumber);

    public int Count(DateOnly from, DateOnly to) => to < from ? 0 : (int)(WorkDaysBefore(to.DayNumber + 1) - WorkDaysBefore(from.DayNumber));

    public int Between(DateOnly from, DateOnly to) =>
        to >= from ? Count(from, to) - (IsWorking(from) ? 1 : 0) : -(Count(to, from) - (IsWorking(to) ? 1 : 0));

    public DateOnly Add(DateOnly date, long count)
    {
        var day = date.DayNumber;
        var index = count switch
        {
            0 => WorkDaysBefore(day),
            > 0 => WorkDaysBefore(day + 1) + count - 1,
            _ => WorkDaysBefore(day) + count
        };
        return DateOnly.FromDayNumber(DayOfIndex(index));
    }

    public ReadOnlySpan<int> ExceptionDays => exceptionDays;

    public IEnumerable<GanttCalendarDay> SpecifiedDays => days.Values;

    public ImmutableArray<GanttWorkingTime> NominalTimes => nominal.Times();

    public ImmutableArray<GanttWorkingTime> WorkingTimesOf(DateOnly date) => ScheduleOf(date.DayNumber).Times();

    public ImmutableArray<GanttWorkingTime> WeekTimes(DayOfWeek day) => weekdays[(int)day].Times();

    public DateTime DayStart(DateOnly date) => Combine(date.DayNumber, Nominal(date.DayNumber).Bounds[0] * TicksPerMinute);

    public DateTime DayEnd(DateOnly date) => Combine(date.DayNumber, Nominal(date.DayNumber).Bounds[^1] * TicksPerMinute);

    public DateTime Place(DateOnly date, bool end) => end ? DayEnd(date) : DayStart(date);

    public long Ticks(DateTime time)
    {
        var (day, offset) = Split(time);
        return (MinutesBefore(day) * TicksPerMinute) + ScheduleOf(day).Worked(offset);
    }

    public double Days(DateTime time)
    {
        var (day, offset) = Split(time);
        var schedule = ScheduleOf(day);
        var fraction = schedule.IsWorking ? schedule.Worked(offset) / (double)(schedule.Minutes * TicksPerMinute) : 0;
        return WorkDaysBefore(day) + fraction;
    }

    public double Days(DateTime from, DateTime to) => Days(to) - Days(from);

    public TimeSpan WorkingTime(DateTime from, DateTime to) => new(Ticks(to) - Ticks(from));

    public long Minutes(DateTime from, DateTime to) => (Ticks(Dates.RoundToMinute(to)) - Ticks(Dates.RoundToMinute(from))) / TicksPerMinute;

    public int Compare(DateTime x, DateTime y) => x == y ? 0 : Ticks(x).CompareTo(Ticks(y));

    public DateTime Snap(DateTime time, TimeSide side) => side switch
    {
        TimeSide.Point => IsOnWorkingTime(time) ? time : At(Ticks(time), TimeSide.Start),
        _ => At(Ticks(time), side)
    };

    public DateTime AddDays(DateTime time, double count, TimeSide side) => AtDays(Days(time) + count, Resolve(time, side));

    public DateTime AddTime(DateTime time, long ticks, TimeSide side) => At(Ticks(time) + ticks, Resolve(time, side));

    public DateTime AddElapsed(DateTime time, double count, TimeSide side)
    {
        var ticks = Math.Round(count * TimeSpan.TicksPerDay, MidpointRounding.AwayFromZero);
        var result = time.Ticks + ticks;
        if (Double.IsNaN(result) || (result < 0) || (result > DateTime.MaxValue.Ticks))
        {
            throw Dates.OutOfRange();
        }

        return Snap(new DateTime((long)result), side);
    }

    public DateTime AtDays(double position, TimeSide side)
    {
        var whole = Math.Floor(position);
        if (Double.IsNaN(whole) || (whole < 0) || (whole > Int32.MaxValue))
        {
            throw Dates.OutOfRange();
        }

        var index = (long)whole;
        var past = index == WorkDaysBefore(Dates.MaxDay + 1);
        var day = DayOfIndex(past ? index - 1 : index);
        var schedule = ScheduleOf(day);
        var minutes = (long)Math.Round((position - whole + (past ? 1 : 0)) * schedule.Minutes, MidpointRounding.AwayFromZero);
        return At((MinutesBefore(day) + minutes) * TicksPerMinute, side);
    }

    public DateTime At(long ticks, TimeSide side)
    {
        var finish = side == TimeSide.Finish;
        if ((ticks < 0) || (finish && (ticks == 0)) || (ticks > MinutesBefore(Dates.MaxDay + 1) * TicksPerMinute) || (!finish && (ticks == MinutesBefore(Dates.MaxDay + 1) * TicksPerMinute)))
        {
            throw Dates.OutOfRange();
        }

        var day = DayPast((finish ? ticks - 1 : ticks) / TicksPerMinute, blockMinutes, minuteChanges);
        var offset = ticks - (MinutesBefore(day) * TicksPerMinute);
        var schedule = ScheduleOf(day);
        return Combine(day, finish ? schedule.FinishTime(offset) : schedule.StartTime(offset));
    }

    private static long Before(int day, long[] blocks)
    {
        var (weeks, rest) = Math.DivRem(day, 7);
        return (weeks * blocks[7]) + blocks[rest];
    }

    private static (int Day, long Offset) Split(DateTime time) => ((int)(time.Ticks / TimeSpan.TicksPerDay), time.Ticks % TimeSpan.TicksPerDay);

    private static DateTime Combine(int day, long offset)
    {
        var ticks = (day * TimeSpan.TicksPerDay) + offset;
        return ticks > DateTime.MaxValue.Ticks ? throw Dates.OutOfRange() : new DateTime(ticks);
    }

    private TimeSide Resolve(DateTime time, TimeSide side)
    {
        if (side != TimeSide.Point)
        {
            return side;
        }

        var (day, offset) = Split(time);
        var bounds = ScheduleOf(day).Bounds;
        for (var i = 0; i < bounds.Length; i += 2)
        {
            if (offset == bounds[i] * TicksPerMinute)
            {
                return TimeSide.Start;
            }

            if (offset == bounds[i + 1] * TicksPerMinute)
            {
                return TimeSide.Finish;
            }
        }

        return (offset == 0) && EndsAtMidnight(day - 1) ? TimeSide.Finish : TimeSide.Start;
    }

    private bool IsOnWorkingTime(DateTime time)
    {
        var (day, offset) = Split(time);
        var bounds = ScheduleOf(day).Bounds;
        for (var i = 0; i < bounds.Length; i += 2)
        {
            if ((offset >= bounds[i] * TicksPerMinute) && (offset <= bounds[i + 1] * TicksPerMinute))
            {
                return true;
            }
        }

        return (offset == 0) && EndsAtMidnight(day - 1);
    }

    private bool EndsAtMidnight(int day) => (day >= 0) && (ScheduleOf(day).Bounds is [.., MinutesPerDay]);

    private DaySchedule ScheduleOf(int day) => exceptions.TryGetValue(day, out var schedule) ? schedule : weekdays[Dates.Weekday(day)];

    private DaySchedule Nominal(int day)
    {
        var schedule = ScheduleOf(day);
        return schedule.IsWorking ? schedule : nominal;
    }

    private long WorkDaysBefore(int day) => Before(day, blockDays) + dayChanges[LowerBound(day)];

    private long MinutesBefore(int day) => Before(day, blockMinutes) + minuteChanges[LowerBound(day)];

    private int LowerBound(int day)
    {
        if (exceptionDays.Length == 0)
        {
            return 0;
        }

        var index = Array.BinarySearch(exceptionDays, day);
        return index >= 0 ? index : ~index;
    }

    private int DayOfIndex(long index)
    {
        if ((index < 0) || (WorkDaysBefore(Dates.MaxDay + 1) <= index))
        {
            throw Dates.OutOfRange();
        }

        return DayPast(index, blockDays, dayChanges);
    }

    private int DayPast(long count, long[] blocks, long[] changes)
    {
        var low = 0;
        var high = exceptionDays.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (Before(exceptionDays[middle] + 1, blocks) + changes[middle + 1] > count)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        var day = Int64.MaxValue;
        if (blocks[7] > 0)
        {
            var (weeks, rest) = Math.DivRem(count - changes[low], blocks[7]);
            var offset = 0;
            while (blocks[offset + 1] <= rest)
            {
                offset++;
            }

            day = (weeks * 7) + offset;
        }

        return (int)(low < exceptionDays.Length ? Math.Min(day, exceptionDays[low]) : day);
    }

    private sealed class DaySchedule
    {
        private DaySchedule(int[] bounds)
        {
            Bounds = bounds;
            for (var i = 0; i < bounds.Length; i += 2)
            {
                Minutes += bounds[i + 1] - bounds[i];
            }
        }

        public static DaySchedule None { get; } = new([]);

        public static DaySchedule FullDay { get; } = new([0, MinutesPerDay]);

        public int[] Bounds { get; }

        public int Minutes { get; }

        public bool IsWorking => Minutes > 0;

        public static DaySchedule Of(ImmutableArray<GanttWorkingTime> times)
        {
            if (times.IsDefaultOrEmpty)
            {
                return None;
            }

            var ranges = times
                .Select(static x => (Start: Math.Clamp((int)(x.Start.Ticks / TicksPerMinute), 0, MinutesPerDay), End: Math.Clamp((int)(x.End.Ticks / TicksPerMinute), 0, MinutesPerDay)))
                .Where(static x => x.Start < x.End)
                .OrderBy(static x => x.Start)
                .ToList();
            var bounds = new List<int>(ranges.Count * 2);
            foreach (var (start, end) in ranges)
            {
                if ((bounds.Count > 0) && (start <= bounds[^1]))
                {
                    bounds[^1] = Math.Max(bounds[^1], end);
                }
                else
                {
                    bounds.Add(start);
                    bounds.Add(end);
                }
            }

            return bounds.Count == 0 ? None : new DaySchedule([.. bounds]);
        }

        public bool SameAs(DaySchedule other) => Bounds.AsSpan().SequenceEqual(other.Bounds);

        public ImmutableArray<GanttWorkingTime> Times()
        {
            var builder = ImmutableArray.CreateBuilder<GanttWorkingTime>(Bounds.Length / 2);
            for (var i = 0; i < Bounds.Length; i += 2)
            {
                builder.Add(new GanttWorkingTime(TimeSpan.FromMinutes(Bounds[i]), TimeSpan.FromMinutes(Bounds[i + 1])));
            }

            return builder.MoveToImmutable();
        }

        public long Worked(long offset)
        {
            long worked = 0;
            for (var i = 0; i < Bounds.Length; i += 2)
            {
                var start = Bounds[i] * TicksPerMinute;
                if (offset <= start)
                {
                    break;
                }

                worked += Math.Min(offset, Bounds[i + 1] * TicksPerMinute) - start;
            }

            return worked;
        }

        public long StartTime(long worked)
        {
            long total = 0;
            for (var i = 0; i < Bounds.Length; i += 2)
            {
                var length = (Bounds[i + 1] - Bounds[i]) * TicksPerMinute;
                if (worked < total + length)
                {
                    return (Bounds[i] * TicksPerMinute) + (worked - total);
                }

                total += length;
            }

            return Bounds[^1] * TicksPerMinute;
        }

        public long FinishTime(long worked)
        {
            long total = 0;
            for (var i = 0; i < Bounds.Length; i += 2)
            {
                var length = (Bounds[i + 1] - Bounds[i]) * TicksPerMinute;
                if (worked <= total + length)
                {
                    return (Bounds[i] * TicksPerMinute) + (worked - total);
                }

                total += length;
            }

            return Bounds[^1] * TicksPerMinute;
        }
    }
}
