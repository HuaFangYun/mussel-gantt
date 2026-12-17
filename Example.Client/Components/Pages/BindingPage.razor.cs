namespace Example.Client.Components.Pages;

public sealed partial class BindingPage : IDisposable
{
    private static readonly Func<GanttTaskCorrectionContext, GanttTask> ToMonday = MoveToMonday;

    private readonly WorkPlan plan = WorkPlan.Create(DateOnly.FromDateTime(DateTime.Today));

    private readonly Gantt gantt = new();

    private readonly GanttBinding<WorkPlan> binding;

    private int temporary;

    private bool monday;

    private bool snap;

    private IReadOnlyList<GanttColumn>? columns;

    private double? tableWidth;

    public BindingPage()
    {
        binding = gantt.Bind(plan, b => b
            .Tasks(static x => x.Items, t =>
            {
                t.Create = () => new WorkItem { Id = --temporary };
                t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.ParentId).Order(static x => x.Order).Progress(static x => x.Progress);
            })
            .Dependencies(static x => x.Links, static d => d.Predecessor(static x => x.From).Successor(static x => x.To))
            .Resources(static x => x.Workers, r =>
            {
                r.Create = () => new Worker { Id = --temporary };
                r.Id(static x => x.Id).Name(static x => x.Name);
            })
            .Assignments(static x => x.Assignments, static a => a.Task(static x => x.ItemId).Resource(static x => x.WorkerId)));
        gantt.ClearHistory();
        gantt.Changed += OnChanged;
    }

    private Func<GanttTaskCorrectionContext, GanttTask>? Corrector => monday ? ToMonday : null;

    public void Dispose()
    {
        gantt.Changed -= OnChanged;
        binding.Dispose();
    }

    private static string Day(DateTime value) => value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

    private static GanttTask MoveToMonday(GanttTaskCorrectionContext context)
    {
        var task = context.After;
        if ((task.Start.DayOfWeek == DayOfWeek.Monday) || ((context.Before is { } before) && (before.Start == task.Start)))
        {
            return task;
        }

        var ahead = ((int)DayOfWeek.Monday - (int)task.Start.DayOfWeek + 7) % 7;
        var later = (context.Before is null) || (context.Before.Start < task.Start);
        var start = task.Start.AddDays(later ? ahead : ahead - 7);
        var snapshot = context.Snapshot;
        var days = snapshot.CountWorkingDays(DateOnly.FromDateTime(task.Start), DateOnly.FromDateTime(task.Finish));
        var finish = task.Kind == GanttTaskKind.Milestone ? start : snapshot.AddWorkingDays(DateOnly.FromDateTime(start), days - 1).ToDateTime(TimeOnly.FromDateTime(task.Finish));
        return task with { Start = start, Finish = finish };
    }

    private static double Snap(double width) => Math.Round(width / 20) * 20;

    private void OnChanged(object? sender, GanttChangedEventArgs e) => StateHasChanged();

    private void OnTableWidth(double width) => tableWidth = snap ? Snap(width) : width;

    private void OnColumns(IReadOnlyList<GanttColumn> value)
    {
        var before = columns ?? GanttColumn.Defaults;
        columns = snap ? [.. value.Select(x => before.Any(y => (y.Id == x.Id) && y.Width.Equals(x.Width)) ? x : x with { Width = Snap(x.Width) })] : value;
    }

    private void Save()
    {
        var next = plan.Items.Select(static x => x.Id).Append(0).Max();
        foreach (var item in plan.Items.Where(static x => x.Id < 0).ToList())
        {
            item.Id = ++next;
        }

        next = plan.Workers.Select(static x => x.Id).Append(0).Max();
        foreach (var worker in plan.Workers.Where(static x => x.Id < 0).ToList())
        {
            worker.Id = ++next;
        }
    }

    private void ChangeFromOutside()
    {
        if (plan.Items.FirstOrDefault(static x => x.Id == 3) is { } item)
        {
            item.End = item.End.AddDays(7);
        }
    }
}
