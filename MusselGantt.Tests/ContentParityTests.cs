namespace MusselGantt;

using System.Linq.Expressions;
using System.Text.RegularExpressions;

using static MusselGantt.ViewTestData;

using ViewParameters = Bunit.ComponentParameterCollectionBuilder<MusselGantt.MusselGanttView>;

public sealed partial class ContentParityTests : BunitContext
{
    private static readonly GanttColumn[] AllColumns = [.. GanttColumn.Defaults.Select(static x => x with { Visible = true })];

    private static readonly GanttColumn[] ColumnsWithoutSlack = [.. AllColumns.Where(static x => x.Kind != GanttColumnKind.Slack)];

    private static readonly CultureInfo[] Cultures = [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("ja-JP")];

    private static readonly IReadOnlyList<string>?[] Palettes = [null, ["#111111"], ["#111111", "#222222"]];

    private static readonly Func<RandomEdits, Gantt, Action<ViewParameters>>[] Settings =
    [
        static (random, _) => Set(static p => p.Columns, random.Next(2) == 0 ? AllColumns : ColumnsWithoutSlack),
        static (random, gantt) => Set(static p => p.Baseline, random.Next(2) == 0 ? gantt.Snapshot : null),
        static (random, _) => Set(static p => p.ShowCriticalPath, random.Next(2) == 0),
        static (random, _) => Set(static p => p.CriticalSlackLimit, random.Next(3)),
        static (random, _) => Set(static p => p.MultipleCriticalPaths, random.Next(2) == 0),
        static (random, _) => Set(static p => p.TaskFilter, random.Next(4) == 0 ? static x => x.Progress < 50 : null),
        static (random, _) => Set(static p => p.RowHeight, random.Next(3) == 0 ? 36 : 28),
        static (random, _) => Set(static p => p.ShowProgressLine, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ShowLateTasks, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ShowTotalRow, random.Next(2) == 0),
        static (random, _) => Set(static p => p.ReadOnly, random.Next(4) == 0),
        static (random, _) => Set(static p => p.ProgressDate, random.Next(3) == 0 ? GanttProgressDate.Today : GanttProgressDate.StatusDate),
        static (random, _) => Set(static p => p.ViewMode, random.Next(5) == 0 ? GanttViewMode.Resources : GanttViewMode.Tasks),
        static (random, _) => Set(static p => p.Precision, random.Next(2) == 0 ? GanttPrecision.Hour : GanttPrecision.Day),
        static (random, _) => Set(static p => p.DurationUnit, random.Next(2) == 0 ? GanttDurationUnit.WorkingHours : null),
        static (random, _) => Set(static p => p.Numbering, random.Next(3) == 0 ? GanttNumbering.Wbs : GanttNumbering.Row),
        static (random, _) => Set(static p => p.SingleDayBars, random.Next(2) == 0),
        static (random, _) => Set(static p => p.BarLabels, (GanttBarLabels)random.Next(8)),
        static (random, _) => Set(static p => p.ColorMode, (GanttColorMode)random.Next(3)),
        static (random, _) => Set(static p => p.AutoColorLevel, random.Next(3)),
        static (random, _) => Set(static p => p.Palette, random.Pick(Palettes)),
        static (random, _) => Set(static p => p.Culture, random.Pick(Cultures)),
        static (random, gantt) => Set(static p => p.TaskClass, random.Next(2) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 4 == 0 ? "marked" : null : null),
        static (random, gantt) => Set(static p => p.TooltipText, random.Next(3) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 3 == 0 ? $"{x.Name} at {gantt.Snapshot.Version}" : null : null),
        static (random, gantt) => Set(static p => p.TaskPermissions, random.Next(3) == 0 ? x => (x.Id.Length + gantt.Snapshot.Version) % 3 == 0 ? GanttTaskPermissions.Progress : GanttTaskPermissions.All : null)
    ];

    public ContentParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Theory]
    [InlineData(12, 40)]
    public async Task KeptRowsBarsAndLinesMatchANewView(int seeds, int steps)
    {
        for (var seed = 1; seed <= seeds; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var settings = Settings.Select(x => x(random, gantt)).ToArray();
            string[] collapsed = random.Next(3) == 0 ? [.. gantt.Snapshot.Tasks.Select(static x => x.Id).Where(_ => random.Next(6) == 0)] : [];
            var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, collapsed, settings));
            for (var step = 0; step < steps; step++)
            {
                var context = $"seed {seed}, step {step}:";
                if (random.Next(4) == 0)
                {
                    var index = random.Next(settings.Length);
                    settings[index] = Settings[index](random, gantt);
                    view.Render(settings[index]);
                    context = $"{context} setting {index};";
                }

                for (var count = random.Next(3); count > 0; count--)
                {
                    context = $"{context} {RowParityTests.Write(random, gantt)};";
                }

                if (random.Next(6) == 0)
                {
                    gantt.SetStatusDate(F(Nov(2 + random.Next(20))));
                }

                if ((random.Next(6) == 0) && !gantt.Snapshot.Resources.IsEmpty)
                {
                    gantt.Replace(random.Pick(gantt.Snapshot.Resources) with { Name = $"member {step}" });
                }

                await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ReapplyFilter, null, null));
                AssertSame(await NewContentAsync(gantt, CollapsedIn(view), settings), Content(view), context);
            }

            await DisposeComponentsAsync();
        }
    }

    [Fact]
    public async Task AChangedSettingIsShownWithoutAWrite()
    {
        var random = new RandomEdits(1);
        var gantt = random.CreateGantt();
        var settings = Settings.Select(x => x(random, gantt)).ToArray();
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], settings));
        for (var index = 0; index < settings.Length; index++)
        {
            for (var count = 0; count < 5; count++)
            {
                var context = $"setting {index}, change {count}: {RowParityTests.Write(random, gantt)};";
                await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ReapplyFilter, null, null));
                settings[index] = Settings[index](random, gantt);
                view.Render(settings[index]);
                AssertSame(await NewContentAsync(gantt, CollapsedIn(view), settings), Content(view), context);
            }
        }
    }

    [Fact]
    public async Task ALineStartsAgainWhenItsMarkBecomesAGroup()
    {
        var gantt = Create([Task("b", Nov(4), Nov(5)), Task("a", Nov(2), Nov(2))], [Link("a", "b")]);
        var view = Render<MusselGanttView>(parameters => Apply(parameters, gantt, [], []));
        await view.InvokeAsync(() => gantt.Add(Task("c", Nov(2), Nov(2), "a")));

        AssertSame(await NewContentAsync(gantt, [], []), Content(view), "a child in the first task:");
    }

    private static async Task<string> NewContentAsync(Gantt gantt, string[] collapsed, IEnumerable<Action<ViewParameters>> settings)
    {
        var context = new BunitContext();
        await using (context.ConfigureAwait(true))
        {
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            context.JSInterop.SetupModule(MusselGanttView.ModulePath);
            return Content(context.Render<MusselGanttView>(parameters => Apply(parameters, gantt, collapsed, settings)));
        }
    }

    private static void AssertSame(string expected, string actual, string context)
    {
        if (String.Equals(expected, actual, StringComparison.Ordinal))
        {
            return;
        }

        var at = expected.Zip(actual).TakeWhile(static x => x.First == x.Second).Count();
        Assert.Fail($"{context}\n- {Around(expected, at)}\n+ {Around(actual, at)}");

        static string Around(string text, int at) => text[Math.Max(0, at - 400)..Math.Min(text.Length, at + 200)];
    }

    private static string Content(IRenderedComponent<MusselGanttView> view)
    {
        var markup = view.Markup;
        var id = ViewId().Match(markup).Groups[1].Value;
        var calendars = new List<string>();
        return CalendarKey().Replace(markup[markup.IndexOf('>', StringComparison.Ordinal)..].Replace(id, "view", StringComparison.Ordinal), x =>
        {
            if (!calendars.Contains(x.Value))
            {
                calendars.Add(x.Value);
            }

            return $"data-calendar=\"{calendars.IndexOf(x.Value)}\"";
        });
    }

    private static string[] CollapsedIn(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-row[aria-expanded='false']").Select(static x => x.GetAttribute("data-id")!).Distinct(StringComparer.Ordinal)];

    private static void Apply(ViewParameters parameters, Gantt gantt, string[] collapsed, IEnumerable<Action<ViewParameters>> settings)
    {
        parameters
            .Add(static p => p.Gantt, gantt)
            .Add(static p => p.TimeRange, new GanttTimeRange(S(Nov(1)), S(Nov(30))))
            .Add(static p => p.CollapsedIds, collapsed);
        foreach (var setting in settings)
        {
            setting(parameters);
        }
    }

    private static Action<ViewParameters> Set<T>(Expression<Func<MusselGanttView, T>> parameter, T value) => parameters => parameters.Add(parameter, value);

    [GeneratedRegex("mussel-gantt-arrow-([0-9A-Za-z_-]{8})\"")]
    private static partial Regex ViewId();

    [GeneratedRegex("data-calendar=\"[0-9]+\"")]
    private static partial Regex CalendarKey();
}
