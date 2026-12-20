namespace MusselGantt;

using System.Text;

using MusselGantt.Internal;

using static MusselGantt.ViewTestData;

public sealed class ChangePreviewTests : BunitContext
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly BunitJSModuleInterop module;

    public ChangePreviewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule(MusselGanttView.ModulePath);
    }

    [Fact]
    public async Task PushedTasksAreShownInPlaceUntilTheMoveIsConfirmed()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var version = gantt.Snapshot.Version;
        var changing = new List<GanttTaskChangingEventArgs>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.TaskChanging, changing.Add));

        var pending = Move(view, "a", Nov(4));
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));

        Assert.Equal((Nov(2), Nov(6)), DatesOf(gantt, "a"));
        Assert.Empty(changing);
        Assert.Equal(["Tasks to be rescheduled: 3"], Lines(controller, 0));
        Assert.Equal(version.ToString(CultureInfo.InvariantCulture), view.Find(".mussel-gantt").GetAttribute("data-version"));
        Assert.Equal(["a", "b", "g", "m"], TentativeBars(view));
        Assert.Equal(Nov(11).DayNumber.ToString(CultureInfo.InvariantCulture), Bar(view, "b").GetAttribute("data-start"));
        var origins = view.FindAll(".mussel-gantt-origins .mussel-gantt-task.mussel-gantt-origin");
        Assert.Equal(4, origins.Count);
        Assert.Equal(Svg.Number(view.Instance.Axis.X(Nov(2))), origins[1].QuerySelector("rect.mussel-gantt-rest")!.GetAttribute("x"));
        Assert.NotNull(origins[2].QuerySelector("circle.mussel-gantt-rest"));
        Assert.Empty(view.FindAll(".mussel-gantt-origins .mussel-gantt-task[data-id]"));
        Assert.Equal(["Finish", "Start"], TentativeCells(view, "a"));
        Assert.Equal(["Finish", "Start"], TentativeCells(view, "b"));
        Assert.Equal(["Duration", "Finish", "Start"], TentativeCells(view, "g"));
        Assert.Empty(TentativeCells(view, "c"));

        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        var result = await Settled(pending);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(4), Nov(10)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "m"));
        Assert.Single(changing);
        Assert.Single(controller.Invocations["hidePreview"]);
        Assert.Empty(view.FindAll(".mussel-gantt-tentative"));
        Assert.Empty(view.FindAll(".mussel-gantt-origins"));
    }

    [Fact]
    public async Task CancelingThePreviewWritesNothingAndRaisesNoRejection()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var before = gantt.Snapshot;
        var rejected = new List<GanttCommitRejectedEventArgs>();
        var changing = new List<GanttTaskChangingEventArgs>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.CommitRejected, rejected.Add).Add(static p => p.TaskChanging, changing.Add));

        var pending = view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Finish, "a", Nov(10).DayNumber, false, before.Version, 0, new GanttSelection { TaskIds = ["a"] }));
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));
        Assert.Equal(["Duration", "Finish"], TentativeCells(view, "a"));
        await view.InvokeAsync(() => view.Instance.AnswerPreview(false));
        var result = await Settled(pending);

        Assert.Equal((false, null, 1), (result.Accepted, result.Reason, result.Rejections));
        Assert.Same(before, gantt.Snapshot);
        Assert.Empty(rejected);
        Assert.Empty(changing);
        Assert.Single(controller.Invocations["hidePreview"]);
        Assert.Empty(view.FindAll(".mussel-gantt-tentative"));
    }

    [Fact]
    public async Task OnlyChangesThatReachOtherTasksOrAddViolationsArePreviewed()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Create(
            [
                Task("p", Nov(2), Nov(4)),
                Task("q", Nov(5), Nov(6)) with { Mode = GanttTaskMode.Manual },
                Task("g", Nov(11), Nov(13)),
                Task("c", Nov(11), Nov(13), "g")
            ],
            [Link("p", "q")]);
        var view = RenderView(gantt);

        var alone = await Settled(Move(view, "c", Nov(16)));
        var manual = await Move(view, "q", Nov(9), alone.Rejections);
        var pending = Move(view, "q", Nov(3), manual.Rejections);
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));

        Assert.Equal(["Tasks to be rescheduled: 1", "New violations: 1"], Lines(controller, 0));
        Assert.Equal(["q"], TentativeBars(view));
        Assert.Contains("mussel-gantt-link-bad", view.Find(".mussel-gantt-links path.mussel-gantt-link").GetAttribute("class"), StringComparison.Ordinal);

        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        await Settled(pending);

        Assert.All([alone, manual], static x => Assert.True(x.Accepted));
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "c"));
        Assert.Equal((Nov(16), Nov(18)), DatesOf(gantt, "g"));
        Assert.Equal((Nov(3), Nov(4)), DatesOf(gantt, "q"));
    }

    [Fact]
    public async Task ThePreviewIsOffByDefaultAndTheCommandTurnsItOn()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var changes = new List<bool>();
        var view = RenderView(gantt, parameters => parameters.Add(static p => p.ShowChangePreviewChanged, changes.Add), false);

        var direct = await Move(view, "a", Nov(3));
        var menu = await view.InvokeAsync(() => view.Instance.MenuAsync("task", null, null));
        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.ChangePreview, null, null));
        var pending = Move(view, "a", Nov(4), direct.Rejections);
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));
        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        await Settled(pending);

        Assert.True(direct.Accepted);
        var item = menu.Single(static x => x.Name == GanttCommands.ChangePreview);
        Assert.Equal(("Preview Changes", false), (item.Label, item.Checked));
        Assert.Equal(GanttCommands.CriticalPath, menu[menu.IndexOf(item) - 1].Name);
        Assert.Equal([true], changes);
        Assert.True(view.Instance.Commands[GanttCommands.ChangePreview].IsChecked);
        Assert.Equal((Nov(4), Nov(10)), DatesOf(gantt, "a"));
    }

    [Fact]
    public async Task CommandsThatPushTasksArePreviewedButCalculatingTheProjectIsNot()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Loaded("""{"format":"mussel-gantt","version":3,"tasks":[{"id":"x","name":"x","start":"2026-11-02","finish":"2026-11-04"},{"id":"y","name":"y","start":"2026-11-02","finish":"2026-11-03"},{"id":"u","name":"u","start":"2026-11-02","finish":"2026-11-04"},{"id":"v","name":"v","start":"2026-11-02","finish":"2026-11-03"}],"dependencies":[{"predecessor":"u","successor":"v"}],"resources":[]}""");
        var view = RenderView(gantt);
        var selection = new GanttSelection { TaskIds = ["x", "y"] };

        var pending = view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Link, selection, null));
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));

        Assert.Null(gantt.Snapshot.FindDependency("x", "y"));
        Assert.Equal(["y"], TentativeBars(view));

        await view.InvokeAsync(() => view.Instance.AnswerPreview(false));
        await Settled(pending);
        Assert.Null(gantt.Snapshot.FindDependency("x", "y"));

        var again = view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Link, selection, null));
        await view.WaitForAssertionAsync(() => Assert.Equal(2, controller.Invocations["showPreview"].Count));
        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        await Settled(again);

        Assert.NotNull(gantt.Snapshot.FindDependency("x", "y"));
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "y"));
        Assert.Equal((Nov(2), Nov(3)), DatesOf(gantt, "v"));

        await view.InvokeAsync(() => view.Instance.ExecuteFromScriptAsync(GanttCommands.Reschedule, null, null));

        Assert.Equal(2, controller.Invocations["showPreview"].Count);
        Assert.Equal((Nov(5), Nov(6)), DatesOf(gantt, "v"));
    }

    [Fact]
    public async Task ChangesWhileWaitingPlanThePreviewAgain()
    {
        var controller = module.SetupModule("attach", static _ => true);
        var gantt = Sample();
        var view = RenderView(gantt);

        var pending = Move(view, "a", Nov(4));
        await view.WaitForAssertionAsync(() => Assert.Single(controller.Invocations["showPreview"]));
        await view.InvokeAsync(() => gantt.Disconnect("b", "m"));
        await view.WaitForAssertionAsync(() => Assert.Equal(2, controller.Invocations["showPreview"].Count));

        Assert.Equal(["Tasks to be rescheduled: 2"], Lines(controller, 1));
        Assert.DoesNotContain("m", TentativeBars(view));

        await view.InvokeAsync(() => view.Instance.AnswerPreview(true));
        var result = await Settled(pending);

        Assert.True(result.Accepted);
        Assert.Equal((Nov(4), Nov(10)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(10), Nov(10)), DatesOf(gantt, "m"));
    }

    private static string[] Lines(BunitJSModuleInterop controller, int index) =>
        ((IEnumerable<string>)controller.Invocations["showPreview"][index].Arguments[0]!).ToArray();

    private static Gantt Loaded(string json)
    {
        var gantt = new Gantt();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        gantt.Load(stream);
        return gantt;
    }

    private static Task<T> Settled<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    private static Task Settled(Task task) => task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

    private static AngleSharp.Dom.IElement Bar(IRenderedComponent<MusselGanttView> view, string id) =>
        view.Find($".mussel-gantt-bars .mussel-gantt-task[data-id='{id}']");

    private static string[] TentativeBars(IRenderedComponent<MusselGanttView> view) =>
        [.. view.FindAll(".mussel-gantt-bars .mussel-gantt-task.mussel-gantt-tentative").Select(static x => x.GetAttribute("data-id")!).Order(StringComparer.Ordinal)];

    private static string[] TentativeCells(IRenderedComponent<MusselGanttView> view, string id) =>
        [.. view.FindAll($".mussel-gantt-table .mussel-gantt-row[data-id='{id}'] .mussel-gantt-cell.mussel-gantt-tentative").Select(static x => x.GetAttribute("data-col")!).Order(StringComparer.Ordinal)];

    private static Task<ScriptCommitResult> Move(IRenderedComponent<MusselGanttView> view, string id, DateOnly date, int rejections = 0) =>
        view.InvokeAsync(() => view.Instance.CommitTaskAsync(GanttOperation.Move, id, date.DayNumber, false, view.Instance.Gantt.Snapshot.Version, rejections, new GanttSelection { TaskIds = [id] }));

    private IRenderedComponent<MusselGanttView> RenderView(Gantt gantt, Action<ComponentParameterCollectionBuilder<MusselGanttView>>? configure = null, bool preview = true) =>
        Render<MusselGanttView>(parameters =>
        {
            parameters.Add(static p => p.Gantt, gantt).Add(static p => p.Culture, English);
            if (preview)
            {
                parameters.Add(static p => p.ShowChangePreview, true);
            }

            configure?.Invoke(parameters);
        });
}
