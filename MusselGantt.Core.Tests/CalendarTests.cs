namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class CalendarTests
{
    private static readonly GanttSnapshot Weekdays = new Gantt().Snapshot;

    [Theory]
    [InlineData(6, 1, 9)]
    [InlineData(9, -1, 6)]
    [InlineData(7, 0, 9)]
    [InlineData(4, 0, 4)]
    [InlineData(7, 1, 9)]
    [InlineData(8, -1, 6)]
    [InlineData(2, 5, 9)]
    [InlineData(2, 10, 16)]
    [InlineData(16, -10, 2)]
    public void WorkingDaysAreCountedFromTheDay(int day, int count, int expected)
    {
        Assert.Equal(Nov(expected), Weekdays.AddWorkingDays(Nov(day), count));
    }

    [Theory]
    [InlineData(2, 6, 5)]
    [InlineData(2, 9, 6)]
    [InlineData(7, 8, 0)]
    [InlineData(6, 5, 0)]
    [InlineData(4, 4, 1)]
    public void CountsIncludeBothEnds(int from, int to, int expected)
    {
        Assert.Equal(expected, Weekdays.CountWorkingDays(Nov(from), Nov(to)));
    }

    [Fact]
    public void DaysOfTheCalendarChangeWorkingDays()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar
        {
            Days =
            [
                new GanttCalendarDay { Date = Nov(3), Kind = GanttDayKind.NonWorking, Name = "Holiday", Color = "#ff0000" },
                new GanttCalendarDay { Date = Nov(7), Kind = GanttDayKind.Working }
            ]
        });
        var snapshot = gantt.Snapshot;

        Assert.False(snapshot.IsWorkingDay(Nov(3)));
        Assert.True(snapshot.IsWorkingDay(Nov(7)));
        Assert.Equal(Nov(4), snapshot.AddWorkingDays(Nov(2), 1));
        Assert.Equal(Nov(7), snapshot.AddWorkingDays(Nov(6), 1));
        Assert.Equal(6, snapshot.CountWorkingDays(Nov(2), Nov(9)));
        Assert.Equal("Holiday", snapshot.GetDay(Nov(3))?.Name);
        Assert.Equal("#ff0000", snapshot.GetDay(Nov(3))?.Color);
    }

    [Fact]
    public void NamedDaysKeepTheRuleOfTheWeekday()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar { Days = [new GanttCalendarDay { Date = Nov(5), Name = "Anniversary" }] });

        Assert.True(gantt.Snapshot.IsWorkingDay(Nov(5)));
        Assert.Equal("Anniversary", gantt.Snapshot.GetDay(Nov(5))?.Name);
    }

    [Fact]
    public void DaysOffOfTheWeekCanChange()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar { WeekDays = Off(DayOfWeek.Friday, DayOfWeek.Saturday) });

        Assert.Equal(Nov(8), gantt.Snapshot.AddWorkingDays(Nov(5), 1));
        Assert.Equal(Nov(5), gantt.Snapshot.GetPreviousWorkingDay(Nov(8)));
    }

    [Fact]
    public void EveryDayCanBeAWorkingDay()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar { WeekDays = [] });

        Assert.Equal(Nov(7), gantt.Snapshot.GetNextWorkingDay(Nov(6)));
    }

    [Fact]
    public void LongRunsOfDaysOffAreCrossed()
    {
        var gantt = new Gantt();
        gantt.SetCalendar(new GanttCalendar { Days = [.. Enumerable.Range(0, 3700).Select(static x => new GanttCalendarDay { Date = Nov(9).AddDays(x), Kind = GanttDayKind.NonWorking })] });
        var after = Nov(9).AddDays(3700);
        var expected = gantt.Snapshot.IsWorkingDay(after) ? after : gantt.Snapshot.GetNextWorkingDay(after);

        Assert.Equal(expected, gantt.Snapshot.AddWorkingDays(Nov(6), 1));
        Assert.Equal(Nov(6), gantt.Snapshot.AddWorkingDays(expected, -1));
    }

    [Fact]
    public void AFinishInTheBreakGoesToTheEndOfTheMorning()
    {
        var work = Weekdays.Work;

        Assert.Equal(At(Nov(2), 12), work.Snap(At(Nov(2), 12, 30), TimeSide.Finish));
        Assert.Equal(At(Nov(2), 13), work.Snap(At(Nov(2), 12, 30), TimeSide.Start));
    }

    [Fact]
    public void DatesOutOfRangeThrow()
    {
        Assert.Throws<GanttException>(() => Weekdays.AddWorkingDays(DateOnly.MaxValue, 1));
        Assert.Throws<GanttException>(() => Weekdays.AddWorkingDays(DateOnly.MinValue, -1));
    }

    [Fact]
    public void CountingMatchesWalkingDayByDay()
    {
        var gantt = new Gantt();
        var days = Enumerable.Range(0, 400)
            .Where(static x => ((x * 7) + 3) % 6 == 0)
            .Select(static x => new GanttCalendarDay { Date = Nov(1).AddDays(x), Kind = (x / 6) % 2 == 0 ? GanttDayKind.NonWorking : GanttDayKind.Working })
            .ToArray();
        gantt.SetCalendar(new GanttCalendar { Days = [.. days] });
        var snapshot = gantt.Snapshot;

        for (var start = 0; start < 60; start += 7)
        {
            var from = Nov(1).AddDays(start);
            foreach (var count in new[] { -40, -9, -1, 0, 1, 2, 13, 77 })
            {
                Assert.Equal(Walk(snapshot, from, count), snapshot.AddWorkingDays(from, count));
            }

            var to = from.AddDays(90);
            var expected = 0;
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                expected += snapshot.IsWorkingDay(day) ? 1 : 0;
            }

            Assert.Equal(expected, snapshot.CountWorkingDays(from, to));
        }
    }

    [Fact]
    public void DaysAndTimesMatchWalkingInAnyCalendar()
    {
        GanttWorkingTime[][] times =
        [
            [],
            [new(TimeSpan.Zero, TimeSpan.FromHours(24))],
            [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12)), new(TimeSpan.FromHours(13), TimeSpan.FromHours(17))],
            [new(TimeSpan.FromHours(22), TimeSpan.FromHours(24))]
        ];
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new RandomEdits(seed);
            var work = WorkCalendar.For(new GanttCalendar
            {
                WorkingTimes = [.. random.Pick(times)],
                WeekDays = random.Next(3) == 0 ? [] : [.. Enum.GetValues<DayOfWeek>().Where(_ => random.Next(2) == 0).Select(x => new GanttCalendarWeekDay { Day = x, WorkingTimes = [.. random.Pick(times)] })],
                Days = [.. Enumerable.Range(14, 60).Where(_ => random.Next(4) == 0).Select(x => new GanttCalendarDay { Date = Nov(1).AddDays(x), Kind = random.Pick(Enum.GetValues<GanttDayKind>()), WorkingTimes = [.. random.Pick(times)] })]
            });
            DateOnly[] walked = [.. Enumerable.Range(0, 90).Select(static x => Nov(1).AddDays(x)).Where(work.IsWorking)];
            for (var i = 0; i < walked.Length; i++)
            {
                Assert.Equal(walked[i], work.Add(Nov(1).AddDays(-1), i + 1));
            }

            var first = At(Nov(1), 0);
            DateTime[] hours = [.. Enumerable.Range(0, 90 * 24).Select(x => first.AddHours(x)).Where(x => work.WorkingTimesOf(DateOnly.FromDateTime(x)).Any(y => (y.Start <= x.TimeOfDay) && (x.TimeOfDay < y.End)))];
            for (var i = 0; i < hours.Length; i++)
            {
                Assert.Equal(hours[i], work.AddTime(first, i * TimeSpan.TicksPerHour, TimeSide.Start));
                Assert.Equal(hours[i].AddHours(1), work.AddTime(first, (i + 1) * TimeSpan.TicksPerHour, TimeSide.Finish));
            }
        }
    }

    private static DateOnly Walk(GanttSnapshot snapshot, DateOnly from, int count)
    {
        if (count == 0)
        {
            var day = from;
            while (!snapshot.IsWorkingDay(day))
            {
                day = day.AddDays(1);
            }

            return day;
        }

        var step = count > 0 ? 1 : -1;
        var current = from;
        for (var left = Math.Abs(count); left > 0;)
        {
            current = current.AddDays(step);
            if (snapshot.IsWorkingDay(current))
            {
                left--;
            }
        }

        return current;
    }
}
