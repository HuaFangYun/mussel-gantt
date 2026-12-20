namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class CalendarColumnTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly GanttColumn[] AllColumns = [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })];

    private static readonly GanttCalendar FourDays = new()
    {
        Id = "four",
        Name = "Four days",
        WeekDays =
        [
            new GanttCalendarWeekDay { Day = DayOfWeek.Friday },
            new GanttCalendarWeekDay { Day = DayOfWeek.Saturday },
            new GanttCalendarWeekDay { Day = DayOfWeek.Sunday }
        ]
    };

    public CalendarColumnTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public void TheCalendarColumnsShowTheTaskCalendarAndTheSwitchAndStayEmptyOnGroups()
    {
        var gantt = WithCalendars();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, AllColumns));

        Assert.False(GanttColumn.Defaults.Single(static x => x.Kind == GanttColumnKind.Calendar).Visible);
        Assert.False(GanttColumn.Defaults.Single(static x => x.Kind == GanttColumnKind.IgnoreResourceCalendars).Visible);
        Assert.Equal(("Task Calendar", "Ignore Resource Calendar"), (view.Find(".mussel-gantt-colhead[data-col='Calendar']").TextContent.Trim(), view.Find(".mussel-gantt-colhead[data-col='IgnoreResourceCalendars']").TextContent.Trim()));
        Assert.Equal(("Four days", "Yes", "Four days"), (Cell(view, "g1", "Calendar").TextContent, Cell(view, "g1", "IgnoreResourceCalendars").TextContent, Cell(view, "g1", "Calendar").GetAttribute("data-edit")));
        Assert.Equal((string.Empty, "No"), (Cell(view, "c", "Calendar").TextContent, Cell(view, "c", "IgnoreResourceCalendars").TextContent));
        Assert.Equal((string.Empty, string.Empty), (Cell(view, "g", "Calendar").TextContent, Cell(view, "g", "IgnoreResourceCalendars").TextContent));
        Assert.True(Cell(view, "g", "Calendar").HasAttribute("aria-readonly"));
        Assert.False(Cell(view, "c", "IgnoreResourceCalendars").HasAttribute("aria-readonly"));
        Assert.Equal("Four days\tYes\r\n\tNo\r\n", view.Instance.CopyCells(1, 2, "Calendar", "IgnoreResourceCalendars"));
    }

    [Fact]
    public async Task TheCalendarColumnReadsACalendarNameAndTheTaskKeepsItsWorkingDays()
    {
        var gantt = WithCalendars();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, AllColumns));

        var named = await Commit(view, "c", "Calendar", " four DAYS ");

        Assert.True(named.Accepted);
        Assert.Equal("four", gantt.Find("c")!.CalendarId);
        Assert.Equal((Nov(2), Nov(9)), DatesOf(gantt, "c"));

        var unknown = await Commit(view, "c", "Calendar", "Nights", named.Rejections);
        var cleared = await Commit(view, "c", "Calendar", string.Empty, unknown.Rejections);

        Assert.Equal((false, "The value 'Nights' can't be read."), (unknown.Accepted, unknown.Reason));
        Assert.True(cleared.Accepted);
        Assert.Null(gantt.Find("c")!.CalendarId);
        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "c"));

        await view.InvokeAsync(() => view.Instance.ClearCellsAsync(1, 1, "Calendar", "IgnoreResourceCalendars", Stamp(view), cleared.Rejections, null));

        Assert.Equal((null, true), (gantt.Find("g1")!.CalendarId, gantt.Find("g1")!.IgnoreResourceCalendars));
    }

    [Fact]
    public async Task TheIgnoreColumnReadsYesOrNo()
    {
        var gantt = WithCalendars();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, AllColumns));

        var yes = await Commit(view, "c", "IgnoreResourceCalendars", "YES");
        var blank = await Commit(view, "c", "IgnoreResourceCalendars", " ", yes.Rejections);

        Assert.True(gantt.Find("c")!.IgnoreResourceCalendars);

        var no = await Commit(view, "c", "IgnoreResourceCalendars", "no", blank.Rejections);
        var maybe = await Commit(view, "c", "IgnoreResourceCalendars", "maybe", no.Rejections);

        Assert.All([yes, blank, no], static x => Assert.True(x.Accepted));
        Assert.False(gantt.Find("c")!.IgnoreResourceCalendars);
        Assert.Equal((false, "The value 'maybe' can't be read."), (maybe.Accepted, maybe.Reason));
    }

    [Fact]
    public async Task GroupsAndTasksWithoutTheDatesPermissionCannotTakeACalendar()
    {
        var gantt = WithCalendars();
        var view = RenderView(gantt, static parameters => parameters
            .Add(static p => p.Columns, AllColumns)
            .Add(static p => p.TaskPermissions, static t => t.Id == "c" ? GanttTaskPermissions.All & ~GanttTaskPermissions.Dates : GanttTaskPermissions.All));

        var locked = await Commit(view, "c", "Calendar", "Four days");
        var group = await Commit(view, "g", "IgnoreResourceCalendars", "Yes", locked.Rejections);

        Assert.Equal((false, "This task can't be changed."), (locked.Accepted, locked.Reason));
        Assert.False(group.Accepted);
        Assert.True(Cell(view, "c", "Calendar").HasAttribute("aria-readonly"));
        Assert.Equal((null, false), (gantt.Find("c")!.CalendarId, gantt.Find("g")!.IgnoreResourceCalendars));
    }

    [Theory]
    [InlineData("Calendar", "Four days")]
    [InlineData("Resources", "Ray")]
    public async Task ATaskMadeInTheEmptyRowGoesToTheWorkingTimeOfTheCalendarTypedForIt(string column, string text)
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, FourDays], GanttCalendar.Default.Id);
        gantt.Add(new GanttResource { Id = "ray", Name = "Ray", CalendarId = FourDays.Id });
        gantt.Add(Task("f", Nov(6), Nov(6)));
        gantt.ClearHistory();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, AllColumns));

        var typed = await Commit(view, null, column, text);

        Assert.True(typed.Accepted);
        var made = gantt.Snapshot.Tasks[^1];
        Assert.Equal((S(Nov(9)), F(Nov(9))), (made.Start, made.Finish));
    }

    [Fact]
    public async Task AGroupCannotTakeACalendarFromTheCalendarColumn()
    {
        var gantt = WithCalendars();
        var view = RenderView(gantt, static parameters => parameters.Add(static p => p.Columns, AllColumns));

        var group = await Commit(view, "g", "Calendar", "Four days");

        Assert.Equal((false, "This task can't be changed."), (group.Accepted, group.Reason));
        Assert.Null(gantt.Find("g")!.CalendarId);
    }

    [Fact]
    public async Task TheResourcesColumnShowsAndReadsTheUnits()
    {
        var gantt = Sample();
        gantt.Add(new GanttResource { Id = "k", Name = "Kim" });
        gantt.Add(new GanttResource { Id = "l", Name = "Lee" });
        gantt.Add(new GanttResource { Id = "t", Name = "Team [A]" });
        gantt.Replace(gantt.Find("c")! with { Assignments = [new("k", 50), new("l")] });
        var view = RenderView(gantt);

        Assert.Equal("Kim[50%],Lee", Cell(view, "c", "Resources").TextContent);

        var typed = await Commit(view, "c", "Resources", "kim, Lee [25%], Park［30％］, Team [A]");

        Assert.True(typed.Accepted);
        Assert.Equal([("Kim", 50), ("Lee", 25), ("Park", 30), ("Team [A]", 100)], Assigned(gantt, "c"));

        var team = await Commit(view, "c", "Resources", "Team [A][200%]", typed.Rejections);

        Assert.Equal([("Team [A]", 200)], Assigned(gantt, "c"));
        Assert.Equal("Team [A][200%]\r\n", view.Instance.CopyCells(4, 4, "Resources", "Resources"));

        var count = gantt.Snapshot.Resources.Length;
        var broken = await Commit(view, "c", "Resources", "Mori, Kim[half]", team.Rejections);

        Assert.Equal((false, "The value 'half' can't be read."), (broken.Accepted, broken.Reason));
        Assert.Equal(count, gantt.Snapshot.Resources.Length);
        Assert.Equal([("Team [A]", 200)], Assigned(gantt, "c"));
    }

    [Fact]
    public void TheTooltipNamesACalendarOtherThanTheProjectCalendar()
    {
        var gantt = WithCalendars();
        gantt.Replace(gantt.Find("c")! with { CalendarId = GanttCalendar.Default.Id });
        var view = RenderView(gantt);

        Assert.Contains("\nTask Calendar: Four days", Title(view, "g1"), StringComparison.Ordinal);
        Assert.DoesNotContain("Task Calendar", Title(view, "c"), StringComparison.Ordinal);
    }

    private static Gantt WithCalendars()
    {
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, FourDays], GanttCalendar.Default.Id);
        using (gantt.BeginUpdate())
        {
            gantt.Add(Task("g", Nov(2), Nov(2)));
            gantt.Add(Task("g1", Nov(2), Nov(5), "g") with { CalendarId = FourDays.Id, IgnoreResourceCalendars = true });
            gantt.Add(Task("c", Nov(2), Nov(6)));
        }

        gantt.ClearHistory();
        return gantt;
    }

    private static List<(string Name, int Units)> Assigned(Gantt gantt, string id) =>
        [.. gantt.Find(id)!.Assignments.Select(x => (gantt.Snapshot.FindResource(x.ResourceId)!.Name, x.Units))];

    private static AngleSharp.Dom.IElement Cell(IRenderedComponent<MusselGanttView> view, string id, string column) =>
        view.Find($".mussel-gantt-table .mussel-gantt-row[data-id='{id}'] [data-col='{column}']");

    private static string Title(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}'] title").TextContent;

    private static Task<ScriptCommitResult> Commit(IRenderedComponent<MusselGanttView> view, string? id, string column, string text, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitCellAsync(id, column, text, view.Instance.Gantt.Snapshot.Version, rejections, null));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            configure?.Invoke(parameters);
        });
}
