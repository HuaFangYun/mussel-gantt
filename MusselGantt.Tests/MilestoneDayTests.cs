namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class MilestoneDayTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public MilestoneDayTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void AMilestoneAtMidnightShowsTheDayItEndsInTheTableTheTimelineAndTheTooltip()
    {
        var gantt = AroundTheClock(
            MilestoneAt("m", At(Nov(11), 0)) with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(11), 0)) },
            MilestoneAt("late", At(Nov(11), 0)) with { Mode = GanttTaskMode.Manual, Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(12), 0)) });
        var view = RenderView(gantt, GanttPrecision.Day, 24, gantt.Snapshot);
        var axis = view.Instance.Axis;
        var left = axis.X(Nov(10));

        Assert.Equal(["Tue 11/10/2026", "Tue 11/10/2026", "Tue 11/10/2026", "Tue 11/10/2026"], Texts(view, "m", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.ConstraintDate, GanttColumnKind.BaselineStart));
        Assert.Equal(["11/10/2026", "11/10/2026"], Attributes(view, "m", "data-edit", GanttColumnKind.Start, GanttColumnKind.ConstraintDate));
        Assert.Equal([Day(Nov(10)), Day(Nov(10)), Day(Nov(10))], Attributes(view, "m", "data-day", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.ConstraintDate));
        var bar = view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='m']");
        Assert.Equal((Day(Nov(10)), Day(Nov(10))), (bar.GetAttribute("data-start"), bar.GetAttribute("data-finish")));
        Assert.StartsWith($"translate({Svg.Number(left + (axis.DayWidth / 2))},", bar.QuerySelector(".mussel-gantt-diamond")!.GetAttribute("transform"), StringComparison.Ordinal);
        Assert.Equal($"M{Svg.Number(left + 4)} 3H{Svg.Number(left)}V25H{Svg.Number(left + 4)}", bar.QuerySelector("path.mussel-gantt-constraint")!.GetAttribute("d"));
        Assert.Equal($"translate({Svg.Number(left + (axis.DayWidth / 2))},0) rotate(45)", view.Find(".mussel-gantt-baselines .mussel-gantt-baseline[data-id='m'] rect.mussel-gantt-baseline-diamond").GetAttribute("transform"));
        var tooltip = bar.QuerySelector("title")!.TextContent;
        Assert.StartsWith("m\nTue 11/10/2026 – Tue 11/10/2026\n", tooltip, StringComparison.Ordinal);
        Assert.Contains("\nBaseline: Tue 11/10/2026 – Tue 11/10/2026 (", tooltip, StringComparison.Ordinal);
        Assert.EndsWith("\nStart No Earlier Than: Tue 11/10/2026", tooltip, StringComparison.Ordinal);
        Assert.Contains("\nThe start date is before Wed 11/11/2026 (Start No Earlier Than).", view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='late'] title").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheHourPrecisionAMilestoneAtMidnightIsWrittenAsTheEndOfTheDayBefore()
    {
        var gantt = AroundTheClock(MilestoneAt("m", At(Nov(11), 0)) with { Constraint = new GanttConstraint(GanttConstraintType.MustStartOn, At(Nov(11), 0)) });
        var view = RenderView(gantt, GanttPrecision.Hour, 240);

        Assert.Equal(["Tue 11/10/2026 24:00", "Tue 11/10/2026 24:00", "Tue 11/10/2026 24:00"], Texts(view, "m", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.ConstraintDate));
        Assert.Equal(["11/10/2026 24:00", "11/10/2026 24:00"], Attributes(view, "m", "data-edit", GanttColumnKind.Start, GanttColumnKind.ConstraintDate));
        Assert.Equal(["24:00", "24:00", "24:00"], Attributes(view, "m", "data-time", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.ConstraintDate));
        Assert.StartsWith($"translate({Svg.Number(view.Instance.Axis.X(At(Nov(11), 0)))},", view.Find(".mussel-gantt-bars .mussel-gantt-task[data-id='m'] .mussel-gantt-diamond").GetAttribute("transform"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADateTypedForAMilestoneAndItsConstraintIsTheDateTheyShow()
    {
        var gantt = AroundTheClock(MilestoneAt("m", At(Nov(5), 0)));
        var view = RenderView(gantt, GanttPrecision.Day, 24);

        var start = await Commit(view, "m", "Start", "11/10/2026");
        Assert.Equal((At(Nov(11), 0), At(Nov(11), 0)), (gantt.Find("m")!.Start, gantt.Find("m")!.Finish));
        Assert.Equal(["Tue 11/10/2026", "Tue 11/10/2026"], Texts(view, "m", GanttColumnKind.Start, GanttColumnKind.Finish));
        var type = await Commit(view, "m", "Constraint", "snet", start.Rejections);
        Assert.Equal(new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(11), 0)), gantt.Find("m")!.Constraint);
        var date = await Commit(view, "m", "ConstraintDate", "11/12/2026", type.Rejections);

        Assert.All([start, type, date], static x => Assert.True(x.Accepted, x.Reason));
        Assert.Equal((new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(13), 0)), At(Nov(13), 0)), (gantt.Find("m")!.Constraint, gantt.Find("m")!.Start));
        Assert.Equal(["Thu 11/12/2026", "Thu 11/12/2026", "Thu 11/12/2026"], Texts(view, "m", GanttColumnKind.Start, GanttColumnKind.Finish, GanttColumnKind.ConstraintDate));
    }

    [Fact]
    public async Task AMilestoneDraggedToADayLandsOnThatDay()
    {
        var gantt = AroundTheClock(MilestoneAt("m", At(Nov(11), 0)));
        var view = RenderView(gantt, GanttPrecision.Day, 24);

        var moved = await view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Move, "m", Nov(20).DayNumber, false, gantt.Snapshot.Version, 0, null));

        Assert.True(moved.Accepted, moved.Reason);
        Assert.Equal(At(Nov(21), 0), gantt.Find("m")!.Start);
        Assert.Equal(["Fri 11/20/2026"], Texts(view, "m", GanttColumnKind.Start));
    }

    [Fact]
    public async Task AMilestoneDroppedInTheDayPrecisionGoesToTheEndOfThatDay()
    {
        var gantt = AroundTheClock(MilestoneAt("m", At(Nov(11), 0)));
        var view = RenderView(gantt, GanttPrecision.Day, 24);

        var dropped = await view.InvokeAsync(() => view.Instance.CommitDropAsync(new ScriptDropItem("w1", "Work", null, 0, null), Nov(12).DayNumber, false, 0, Stamp(view), 0, null));

        Assert.True(dropped.Accepted, dropped.Reason);
        Assert.Equal((GanttTaskKind.Milestone, At(Nov(13), 0)), (gantt.Find(dropped.Id!)!.Kind, gantt.Find(dropped.Id!)!.Start));
        Assert.Equal(["Thu 11/12/2026"], Texts(view, dropped.Id!, GanttColumnKind.Start));
    }

    [Fact]
    public async Task FillingTheStartsOfMilestonesStepsFromTheDaysTheyShow()
    {
        var gantt = AroundTheClock(MilestoneAt("a", At(Nov(11), 0)), MilestoneAt("b", At(Nov(12), 0)), MilestoneAt("c", At(Nov(3), 0)));
        var view = RenderView(gantt, GanttPrecision.Day, 24);

        var filled = await view.InvokeAsync(() => view.Instance.FillAsync(0, 1, "Start", "Start", 2, false, Stamp(view), 0, null));

        Assert.True(filled.Accepted, filled.Reason);
        Assert.Equal(At(Nov(13), 0), gantt.Find("c")!.Start);
        Assert.Equal(["Thu 11/12/2026"], Texts(view, "c", GanttColumnKind.Start));
    }

    [Fact]
    public async Task ARowTypedBelowAMilestoneStartsOnTheDayTheMilestoneShows()
    {
        var gantt = AroundTheClock(MilestoneAt("m", At(Nov(11), 0)));
        var view = RenderView(gantt, GanttPrecision.Day, 24);

        var added = await Commit(view, null, "Name", "New");

        Assert.True(added.Accepted, added.Reason);
        Assert.Equal((At(Nov(10), 0), At(Nov(11), 0)), (gantt.Find(added.Id!)!.Start, gantt.Find(added.Id!)!.Finish));
    }

    [Fact]
    public void TheLanesOfACollapsedPersonTakeTheDayAMilestoneShows()
    {
        var gantt = AroundTheClock(
            new GanttTask { Id = "t", Name = "t", Start = At(Nov(10), 0), Finish = At(Nov(11), 0), Assignments = [new GanttAssignment("r")] },
            MilestoneAt("m", At(Nov(11), 0)) with { Assignments = [new GanttAssignment("r")] },
            new GanttTask { Id = "w", Name = "w", Start = At(Nov(11), 0), Finish = At(Nov(12), 0), Assignments = [new GanttAssignment("r")] });

        var layout = new RowLayout(gantt.Snapshot, new RowOptions(["r"]) { ByResource = true });

        Assert.Equal([("t", 0), ("m", 1), ("w", 0)], layout.LanesAt(0).Select(x => (gantt.Snapshot.Tasks[x.Row].Id, x.Lane)));
    }

    private static Gantt AroundTheClock(params GanttTask[] tasks)
    {
        var gantt = new Gantt();
        gantt.SetCalendars([new GanttCalendar { WorkingTimes = [new GanttWorkingTime(TimeSpan.Zero, TimeSpan.FromHours(24))] }], GanttCalendar.Default.Id);
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "r", Name = "R" });
            foreach (var task in tasks)
            {
                gantt.Add(task);
            }
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static GanttTask MilestoneAt(string id, DateTime time) =>
        new() { Id = id, Name = id, Kind = GanttTaskKind.Milestone, Start = time, Finish = time };

    private static string Day(DateOnly date) => date.DayNumber.ToString(CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<MusselGanttView> view, string id, GanttColumnKind kind) =>
        view.Find($".mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell[data-col='{kind}']");

    private static string[] Texts(IRenderedComponent<MusselGanttView> view, string id, params GanttColumnKind[] kinds) => [.. kinds.Select(x => Cell(view, id, x).TextContent)];

    private static string?[] Attributes(IRenderedComponent<MusselGanttView> view, string id, string name, params GanttColumnKind[] kinds) => [.. kinds.Select(x => Cell(view, id, x).GetAttribute(name))];

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string? id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, GanttPrecision precision, double dayWidth, GanttSnapshot? baseline = null) =>
        Render<MusselGanttView>(parameters => parameters
            .Add(static p => p.Gantt, gantt)
            .Add(static p => p.Culture, English)
            .Add(static p => p.Precision, precision)
            .Add(static p => p.DayWidth, dayWidth)
            .Add(static p => p.Baseline, baseline)
            .Add(static p => p.Columns, [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })])
            .Add(static p => p.ScrollPosition, new GanttScrollPosition(At(Nov(2), 0), 0)));
}
