namespace MusselGantt;

using System.Text.Json;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class TimePrecisionTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public TimePrecisionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void AtTheHourPrecisionBarsSitAtTheirTimesAndTheCellsShowTheTimes()
    {
        var view = RenderView(Hours(), GanttPrecision.Hour, 240);
        var axis = view.Instance.Axis;

        var rest = view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a'] rect.mussel-gantt-rest");
        Assert.Equal((Svg.Number(axis.X(At(Nov(2), 10))), Svg.Number(axis.X(At(Nov(3), 15)) - axis.X(At(Nov(2), 10)))), (rest.GetAttribute("x"), rest.GetAttribute("width")));
        var bar = view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a']");
        Assert.Equal((Minutes(At(Nov(2), 10)), Minutes(At(Nov(3), 15))), (bar.GetAttribute("data-start"), bar.GetAttribute("data-finish")));
        Assert.Equal(["Mon 11/2/2026 10:00", "Tue 11/3/2026 15:00", "12h"], Texts(view, "a", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.Duration));
        Assert.Equal(("10:00", "15:00"), (Cell(view, "a", GanttColumnKind.Start).GetAttribute("data-time"), Cell(view, "a", GanttColumnKind.Finish).GetAttribute("data-time")));
        Assert.StartsWith("a\nMon 11/2/2026 10:00 – Tue 11/3/2026 15:00\nDuration: 12h\n", view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a'] title").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheDayPrecisionTheSameTaskFillsWholeDaysAndTheCellsShowOnlyTheDates()
    {
        var view = RenderView(Hours(), GanttPrecision.Day, 24);
        var axis = view.Instance.Axis;

        var rest = view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='a'] rect.mussel-gantt-rest");
        Assert.Equal((Svg.Number(axis.X(Nov(2))), Svg.Number(axis.XEnd(Nov(3)) - axis.X(Nov(2)))), (rest.GetAttribute("x"), rest.GetAttribute("width")));
        Assert.Equal(["Mon 11/2/2026", "Tue 11/3/2026", "1.5d"], Texts(view, "a", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.Duration));
        Assert.Null(Cell(view, "a", GanttColumnKind.Start).GetAttribute("data-time"));
    }

    [Fact]
    public void TheDurationUnitCanBeChosenApartFromThePrecision()
    {
        var days = RenderView(Hours(), GanttPrecision.Hour, 240, static parameters => parameters.Add(static p => p.DurationUnit, GanttDurationUnit.WorkingDays));
        var minutes = RenderView(Hours(), GanttPrecision.Hour, 240, static parameters => parameters.Add(static p => p.DurationUnit, GanttDurationUnit.WorkingMinutes));
        var hours = RenderView(Hours(), GanttPrecision.Day, 24, static parameters => parameters.Add(static p => p.DurationUnit, GanttDurationUnit.WorkingHours));

        Assert.Equal(["1.5d", "720m", "12h"], [Texts(days, "a", GanttColumnKind.Duration)[0], Texts(minutes, "a", GanttColumnKind.Duration)[0], Texts(hours, "a", GanttColumnKind.Duration)[0]]);
    }

    [Fact]
    public void TheHourBandShowsTheDaysAboveTheHoursAndTheQuarterHoursWhenZoomedFurther()
    {
        var hours = RenderView(Hours(), GanttPrecision.Hour, 600);
        var lower = hours.FindAll(".mussel-gantt-scale .mussel-gantt-lower text").Select(static x => x.TextContent).ToList();
        var upper = hours.FindAll(".mussel-gantt-scale .mussel-gantt-upper text").Select(static x => x.TextContent).ToList();
        Assert.Equal(Enumerable.Range(0, 24).Select(static x => x.ToString(CultureInfo.InvariantCulture)), lower.Take(24));
        Assert.NotEmpty(upper);
        Assert.All(upper, static x => Assert.Matches("^(Sun|Mon|Tue|Wed|Thu|Fri|Sat) ", x));

        var quarters = RenderView(Hours(), GanttPrecision.Hour, 2400);
        var marks = quarters.FindAll(".mussel-gantt-scale .mussel-gantt-lower text").Select(static x => x.TextContent).ToList();
        var headings = quarters.FindAll(".mussel-gantt-scale .mussel-gantt-upper text").Select(static x => x.TextContent).ToList();
        Assert.Equal(["00", "15", "30", "45"], marks.Take(4));
        Assert.NotEmpty(headings);
        Assert.All(headings, static x => Assert.Matches("^(Sun|Mon|Tue|Wed|Thu|Fri|Sat) .* [0-9]+:00$", x));

        var day = RenderView(Hours(), GanttPrecision.Day, 600);
        Assert.Equal(64, day.Instance.Axis.DayWidth);
        Assert.NotEmpty(day.FindAll(".mussel-gantt-scale .mussel-gantt-day"));
    }

    [Fact]
    public void TheHourAndQuarterHourBandsStartExactlyAtTheirDayWidths()
    {
        Assert.NotEmpty(RenderView(Hours(), GanttPrecision.Hour, 575).FindAll(".mussel-gantt-scale .mussel-gantt-day"));
        Assert.Equal(["0", "1"], LowerTexts(RenderView(Hours(), GanttPrecision.Hour, 576)).Take(2));
        Assert.Equal(["0", "1"], LowerTexts(RenderView(Hours(), GanttPrecision.Hour, 2303)).Take(2));
        Assert.Equal(["00", "15"], LowerTexts(RenderView(Hours(), GanttPrecision.Hour, 2304)).Take(2));
    }

    [Fact]
    public void TheMaxDayWidthFollowsThePrecisionUnlessItIsGiven()
    {
        Assert.Equal(3456, RenderView(Hours(), GanttPrecision.Hour, 5000).Instance.Axis.DayWidth);
        Assert.Equal(64, RenderView(Hours(), GanttPrecision.Day, 5000).Instance.Axis.DayWidth);
        Assert.Equal(1000, RenderView(Hours(), GanttPrecision.Hour, 5000, static parameters => parameters.Add(static p => p.MaxDayWidth, 1000)).Instance.Axis.DayWidth);
    }

    [Fact]
    public void BarsThatDoNotFillTheirDaysGiveTheirTimesToTheScriptInTheDayPrecision()
    {
        var gantt = Hours();
        gantt.Add(Task("b", Nov(4), Nov(5)));
        var day = RenderView(gantt, GanttPrecision.Day, 24);
        var hour = RenderView(gantt, GanttPrecision.Hour, 240);

        Assert.Equal($"{Minutes(At(Nov(2), 10))} {Minutes(At(Nov(3), 15))}", day.Find(".mussel-gantt-task[data-id='a']").GetAttribute("data-times"));
        Assert.Null(day.Find(".mussel-gantt-task[data-id='b']").GetAttribute("data-times"));
        Assert.Null(hour.Find(".mussel-gantt-task[data-id='a']").GetAttribute("data-times"));
    }

    [Fact]
    public void CirclesThatDoNotFillTheirDayGiveTheirTimesToTheScriptInTheDayPrecision()
    {
        var gantt = Hours();
        gantt.Add(new GanttTask { Id = "c", Name = "c", Start = At(Nov(4), 10), Finish = At(Nov(4), 14) });
        gantt.Add(Task("d", Nov(5), Nov(5)));
        var day = RenderView(gantt, GanttPrecision.Day, 24);

        Assert.Equal($"{Minutes(At(Nov(4), 10))} {Minutes(At(Nov(4), 14))}", day.Find(".mussel-gantt-task.mussel-gantt-dot[data-id='c']").GetAttribute("data-times"));
        Assert.Null(day.Find(".mussel-gantt-task.mussel-gantt-dot[data-id='d']").GetAttribute("data-times"));
    }

    [Fact]
    public void GoingBackToTheDayPrecisionBringsTheDayWidthUnderItsLimitAndReportsIt()
    {
        var reported = new List<double>();
        var view = RenderView(Hours(), GanttPrecision.Hour, 1000, parameters => parameters.Add(static p => p.DayWidthChanged, reported.Add));

        view.Render(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Day));

        Assert.Equal(64, view.Instance.Axis.DayWidth);
        Assert.Equal([64d], reported);
    }

    [Fact]
    public void AWidthGivenWithTheNewPrecisionIsBroughtUnderItsLimitAndReportedOnce()
    {
        var reported = new List<double>();
        var view = RenderView(Hours(), GanttPrecision.Hour, 1000, parameters => parameters.Add(static p => p.DayWidthChanged, reported.Add));

        view.Render(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Day).Add(static p => p.DayWidth, 2000));

        Assert.Equal(64, view.Instance.Axis.DayWidth);
        Assert.Equal([64d], reported);

        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 64));

        Assert.Equal(64, view.Instance.Axis.DayWidth);
        Assert.Equal([64d], reported);
    }

    [Fact]
    public void AWidthOutsideTheLimitsIsBroughtUnderThemAndReportedOnce()
    {
        var reported = new List<double>();
        var view = RenderView(Hours(), GanttPrecision.Day, 24, parameters => parameters.Add(static p => p.DayWidthChanged, reported.Add));

        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 1000));

        Assert.Equal(64, view.Instance.Axis.DayWidth);
        Assert.Equal([64d], reported);

        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 64));
        view.Render(static parameters => parameters.Add(static p => p.DayWidth, 32));

        Assert.Equal(32, view.Instance.Axis.DayWidth);
        Assert.Equal([64d], reported);
    }

    [Fact]
    public async Task GoingBackToTheDayPrecisionKeepsTheTimeAtTheLeftEdge()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var view = RenderView(Hours(), GanttPrecision.Hour, 1000);
        var origin = view.Instance.Axis.Origin.DayNumber;
        await view.InvokeAsync(() => view.Instance.OnScrolledAsync(origin, 3.5, 40));
        var left = DateOnly.FromDayNumber(origin + 3).ToDateTime(new TimeOnly(12, 0));

        view.Render(static parameters => parameters.Add(static p => p.Precision, GanttPrecision.Day));

        var scroll = Assert.Single(controller.Invocations["scrollTo"]);
        Assert.Equal((view.Instance.Axis.X(left), 40d), ((double)scroll.Arguments[0]!, (double)scroll.Arguments[1]!));
    }

    [Fact]
    public void TheOffHoursOfWorkingDaysAreShadedOnlyAtTheHourPrecision()
    {
        var view = RenderView(Hours(), GanttPrecision.Hour, 240);
        var axis = view.Instance.Axis;
        var shade = view.Find(".mussel-gantt-off-days").GetAttribute("d");
        Assert.Contains($"M{Svg.Number(axis.X(Nov(2)))} 0h80v", shade, StringComparison.Ordinal);
        Assert.Contains($"M{Svg.Number(axis.X(At(Nov(2), 12)))} 0h10v", shade, StringComparison.Ordinal);
        Assert.Contains($"M{Svg.Number(axis.X(At(Nov(2), 17)))} 0h70v", shade, StringComparison.Ordinal);

        var day = RenderView(Hours(), GanttPrecision.Day, 24);
        Assert.DoesNotContain($"M{Svg.Number(day.Instance.Axis.X(At(Nov(2), 17)))} ", day.Find(".mussel-gantt-off-days").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWhoseCalendarTakesAwayProjectTimeIsShadedInsideTheRow()
    {
        var gantt = Create(
        [
            new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 8), Finish = At(Nov(6), 17) },
            new GanttTask { Id = "b", Name = "b", Start = At(Nov(2), 8), Finish = At(Nov(6), 12), CalendarId = "mornings" },
            new GanttTask { Id = "c", Name = "c", Start = At(Nov(2), 8), Finish = At(Nov(6), 17), CalendarId = "noWednesday" }
        ]);
        gantt.SetCalendars(
        [
            new GanttCalendar(),
            new GanttCalendar { Id = "mornings", WorkingTimes = [new GanttWorkingTime(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] },
            new GanttCalendar { Id = "noWednesday", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }, new GanttCalendarWeekDay { Day = DayOfWeek.Wednesday }] }
        ], GanttCalendar.Default.Id);

        var hours = RenderView(gantt, GanttPrecision.Hour, 240);
        var axis = hours.Instance.Axis;
        var rowHeight = hours.Instance.RowHeight;
        var path = hours.Find(".mussel-gantt-row-off").GetAttribute("d");
        Assert.Contains($"M{Svg.Number(axis.X(At(Nov(2), 13)))} {Svg.Number(rowHeight)}h40v", path, StringComparison.Ordinal);
        Assert.Contains($"M{Svg.Number(axis.X(At(Nov(4), 8)))} {Svg.Number(rowHeight * 2)}h40v", path, StringComparison.Ordinal);
        Assert.Contains($"M{Svg.Number(axis.X(At(Nov(4), 13)))} {Svg.Number(rowHeight * 2)}h40v", path, StringComparison.Ordinal);
        Assert.DoesNotContain(" 0h", path, StringComparison.Ordinal);

        var days = RenderView(gantt, GanttPrecision.Day, 24);
        var daysPath = days.Find(".mussel-gantt-row-off").GetAttribute("d");
        Assert.Contains($"M{Svg.Number(days.Instance.Axis.X(Nov(4)))} {Svg.Number(rowHeight * 2)}h24v", daysPath, StringComparison.Ordinal);
        Assert.DoesNotContain($" {Svg.Number(rowHeight)}h", daysPath, StringComparison.Ordinal);
        Assert.DoesNotContain($"M{Svg.Number(days.Instance.Axis.X(Nov(4)))} 0h", days.Find(".mussel-gantt-off-days").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BarsOnTheirOwnCalendarsCarryAKeyAndTheScriptGetsThoseCalendars()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Create(
        [
            new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 8), Finish = At(Nov(6), 17) },
            new GanttTask { Id = "b", Name = "b", Start = At(Nov(2), 8), Finish = At(Nov(6), 12), CalendarId = "mornings" },
            new GanttTask { Id = "c", Name = "c", Start = At(Nov(2), 8), Finish = At(Nov(6), 17), CalendarId = "noWednesday" },
            new GanttTask { Id = "d", Name = "d", Start = At(Nov(2), 8), Finish = At(Nov(3), 12), CalendarId = "mornings" }
        ]);
        gantt.SetCalendars([new GanttCalendar(), Mornings(12), NoWednesday()], GanttCalendar.Default.Id);

        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        Assert.Equal((null, "1", "2", "1"), (CalendarKey(view, "a"), CalendarKey(view, "b"), CalendarKey(view, "c"), CalendarKey(view, "d")));
        var sent = ((JsonElement)Assert.Single(module.Invocations["attach"]).Arguments[3]!).GetProperty("taskCalendars");
        Assert.Equal(["1", "2"], sent.EnumerateObject().Select(static x => x.Name));
        Assert.Equal([480, 720], sent.GetProperty("1").GetProperty("weekTimes")[1].EnumerateArray().Select(static x => x.GetInt32()));
        Assert.Contains(3, sent.GetProperty("2").GetProperty("off").EnumerateArray().Select(static x => x.GetInt32()));
        Assert.Empty(controller.Invocations["setTaskCalendars"]);

        await view.InvokeAsync(() => gantt.SetCalendars([new GanttCalendar(), Mornings(11), NoWednesday()], GanttCalendar.Default.Id));

        var changed = (JsonElement)Assert.Single(controller.Invocations["setTaskCalendars"]).Arguments[0]!;
        Assert.Equal([480, 660], changed.GetProperty("1").GetProperty("weekTimes")[1].EnumerateArray().Select(static x => x.GetInt32()));
        Assert.Equal("1", CalendarKey(view, "b"));
    }

    [Fact]
    public void TheTodayLineIsAtTheCurrentTimeAndTheStatusLineAtTheStatusTime()
    {
        var gantt = Hours();
        gantt.SetStatusDate(At(Nov(3), 12));
        var view = RenderView(gantt, GanttPrecision.Hour, 240, static parameters => parameters.Add(static p => p.TimeProvider, new FixedTime(new DateTimeOffset(2026, 11, 2, 10, 30, 0, TimeSpan.Zero))));
        var axis = view.Instance.Axis;

        Assert.Equal(Svg.Number(axis.X(At(Nov(2), 10, 30))), view.Find("line.mussel-gantt-today").GetAttribute("x1"));
        Assert.Equal(Svg.Number(axis.X(At(Nov(3), 12))), view.Find("line.mussel-gantt-status").GetAttribute("x1"));
    }

    [Fact]
    public async Task ATimeTypedIntoADateCellIsKeptAndADateAloneTakesTheWorkingHours()
    {
        var gantt = Hours();
        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        var start = await Commit(view, "a", "Start", "11/3/2026 10:30");
        Assert.Equal(At(Nov(3), 10, 30), gantt.Find("a")!.Start);
        var clock = await Commit(view, "a", "Start", "13:15");
        var finish = await Commit(view, "a", "Finish", "11/4/2026");

        Assert.True(start.Accepted && clock.Accepted && finish.Accepted);
        Assert.Equal((At(Nov(3), 13, 15), At(Nov(4), 17)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        var refused = await Commit(view, "a", "Finish", "11/3/2026 9:00", finish.Rejections);
        Assert.Equal((false, "The finish date is earlier than the start date."), (refused.Accepted, refused.Reason));
    }

    [Fact]
    public async Task BarDragsAtTheHourPrecisionLandOnWorkingTime()
    {
        var gantt = Hours();
        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        var moved = await CommitTask(view, GanttOperation.Move, "a", At(Nov(2), 12, 30), false);
        Assert.True(moved.Accepted);
        Assert.Equal((At(Nov(2), 13), At(Nov(3), 17)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));

        var started = await CommitTask(view, GanttOperation.Start, "a", At(Nov(2), 17, 30), false);
        Assert.True(started.Accepted);
        Assert.Equal((At(Nov(3), 8), At(Nov(3), 17)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));

        var finished = await CommitTask(view, GanttOperation.Finish, "a", At(Nov(4), 7), false);
        Assert.True(finished.Accepted);
        Assert.Equal(At(Nov(3), 17), gantt.Find("a")!.Finish);

        var elapsed = await CommitTask(view, GanttOperation.Move, "a", At(Nov(3), 18), true);
        Assert.True(elapsed.Accepted);
        Assert.Equal((At(Nov(3), 18), At(Nov(4), 3)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
    }

    [Fact]
    public async Task ATaskDrawnAtTheHourPrecisionTakesTheTimesOnWorkingTime()
    {
        var gantt = Hours();
        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        var added = await view.InvokeAsync(() => view.Instance.CommitAddTaskAsync(TimePlace.Minutes(At(Nov(4), 7)), TimePlace.Minutes(At(Nov(4), 11)), false, 0, null));

        Assert.True(added.Accepted);
        Assert.Equal((At(Nov(4), 8), At(Nov(4), 11)), (gantt.Find(added.Id!)!.Start, gantt.Find(added.Id!)!.Finish));
    }

    [Fact]
    public async Task NudgesMoveByOneWorkingHourAtTheHourPrecision()
    {
        var gantt = Hours();
        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        await view.InvokeAsync(() => view.Instance.SelectAsync(["a"]).AsTask());
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.MoveLater, null, null));
        Assert.Equal((At(Nov(2), 11), At(Nov(3), 16)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.EndLater, null, null));
        Assert.Equal(At(Nov(3), 17), gantt.Find("a")!.Finish);
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.EndLater, null, null));
        Assert.Equal(At(Nov(4), 9), gantt.Find("a")!.Finish);
    }

    [Fact]
    public async Task PointerEventsAndTheProjectEdgesCarryTheTimeAtTheHourPrecision()
    {
        GanttElementPointerEventArgs? clicked = null;
        var view = RenderView(Hours(), GanttPrecision.Hour, 240, parameters => parameters.Add(static p => p.ElementClicked, e => clicked = e));

        await view.InvokeAsync(() => view.Instance.OnElementPointerAsync(false, GanttElementKind.Background, null, null, TimePlace.Minutes(At(Nov(5), 14, 45)), false, false, false, false));

        Assert.Equal(At(Nov(5), 14, 45), clicked!.Date);
        var root = view.Find(".mussel-gantt");
        Assert.Equal((Minutes(At(Nov(2), 10)), Minutes(At(Nov(3), 15))), (root.GetAttribute("data-project-start"), root.GetAttribute("data-project-finish")));
    }

    [Fact]
    public void AtTheHourPrecisionTheScriptStartsTwoHoursBeforeTheProjectStart()
    {
        var view = Render<MusselGanttView>(parameters => parameters.Add(static p => p.Gantt, Hours()).Add(static p => p.Culture, English).Add(static p => p.Precision, GanttPrecision.Hour).Add(static p => p.DayWidth, 600));

        var options = (JsonElement)module.Invocations["attach"][0].Arguments[2]!;
        Assert.Equal(view.Instance.Axis.X(At(Nov(2), 8)), options.GetProperty("scrollX").GetDouble());
    }

    private static string? CalendarKey(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}']").GetAttribute("data-calendar");

    private static GanttCalendar Mornings(int end) =>
        new() { Id = "mornings", WorkingTimes = [new GanttWorkingTime(TimeSpan.FromHours(8), TimeSpan.FromHours(end))] };

    private static GanttCalendar NoWednesday() =>
        new() { Id = "noWednesday", WeekDays = [new GanttCalendarWeekDay { Day = DayOfWeek.Saturday }, new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }, new GanttCalendarWeekDay { Day = DayOfWeek.Wednesday }] };

    private static Gantt Hours() => Create([new GanttTask { Id = "a", Name = "a", Start = At(Nov(2), 10), Finish = At(Nov(3), 15) }]);

    private static string Minutes(DateTime time) => TimePlace.Minutes(time).ToString(CultureInfo.InvariantCulture);

    private static List<string> LowerTexts(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-scale .mussel-gantt-lower text").Select(static x => x.TextContent)];

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<MusselGanttView> view, string id, GanttColumnKind kind) =>
        view.Find($".mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell[data-col='{kind}']");

    private static string[] Texts(IRenderedComponent<MusselGanttView> view, string id, params GanttColumnKind[] kinds) => [.. kinds.Select(x => Cell(view, id, x).TextContent)];

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private static Task<ScriptCommitResult> CommitTask(IRenderedComponent<MusselGanttView> view, GanttOperation operation, string id, DateTime time, bool calendarDays) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(operation, id, TimePlace.Minutes(time), calendarDays, view.Instance.Gantt.Snapshot.Version, 0, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, GanttPrecision precision, double dayWidth, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English).Add(static p => p.Precision, precision).Add(static p => p.DayWidth, dayWidth)
                .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0));
            configure?.Invoke(parameters);
        });

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
