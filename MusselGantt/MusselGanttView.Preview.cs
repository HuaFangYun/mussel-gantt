namespace MusselGantt;

using System.Globalization;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private PreviewState? previewing;

    private GanttPreview? ShownPreview => previewing?.Plan.Preview;

    internal static int MovedTasks(GanttPreview preview) => Changed(preview).Count(x => Moved(preview, x) is not null);

    internal static int NewViolations(GanttPreview preview) =>
        Changed(preview).Sum(x => preview.After.GetTaskViolations(x.Id).Select(ViolationKey).Except(preview.Before.GetTaskViolations(x.Id).Select(ViolationKey)).Count());

    internal void AnswerPreview(bool confirmed) => previewing?.Answer.TrySetResult(confirmed);

    private bool Previews(CommitPlan plan) =>
        showChangePreview && (plan.Rejection is null) && plan.Preview!.HasChanges && NeedsPreview(plan.Preview);

    private static bool NeedsPreview(GanttPreview preview)
    {
        var own = OwnTasks(preview);
        foreach (var (id, parts) in preview.Changes.Tasks.Updated)
        {
            if (((parts & GanttChangeParts.Dates) != GanttChangeParts.None) && !own.Contains(id) && !preview.After.HasChildren(id))
            {
                return true;
            }
        }

        return NewViolations(preview) > 0;
    }

    private static HashSet<string> OwnTasks(GanttPreview preview)
    {
        var own = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in preview.Changes.Targets)
        {
            own.Add(id);
            own.UnionWith(preview.Before.GetDescendants(id).Select(static x => x.Id));
            own.UnionWith(preview.After.GetDescendants(id).Select(static x => x.Id));
        }

        return own;
    }

    private static IEnumerable<GanttTask> Changed(GanttPreview preview)
    {
        var after = preview.After;
        var rows = after.DifferingFrom(preview.Before)?.Select(after.RowOf).Where(static x => x >= 0) ?? Enumerable.Range(0, after.Tasks.Length);
        return rows.Where(x => after.SizeAt(x) == 1).Select(x => after.Tasks[x]);
    }

    private static (string TaskId, GanttTaskEnd End, GanttDependencyKey? Dependency, bool Constraint) ViolationKey(GanttViolation violation) =>
        (violation.TaskId, violation.End, violation.Dependency?.Key, violation.Constraint is not null);

    private static GanttTask? Moved(GanttPreview preview, GanttTask task) =>
        (preview.Before.Find(task.Id) is { } origin) && ((origin.Start != task.Start) || (origin.Finish != task.Finish)) ? origin : null;

    private async Task<CommitPlan?> PreviewAsync(CommitPlan plan, Func<CommitPlan> replan)
    {
        var state = new PreviewState(plan, replan);
        previewing = state;
        try
        {
            StateHasChanged();
            await ShowPreviewAsync(state).ConfigureAwait(true);
            if (!await state.Answer.Task.ConfigureAwait(true))
            {
                return null;
            }

            return ReferenceEquals(state.Plan.Preview!.Before, Gantt.Snapshot) ? state.Plan : replan();
        }
        finally
        {
            previewing = null;
            if (!IsDisposed)
            {
                StateHasChanged();
            }

            await RunScriptAsync("hidePreview").ConfigureAwait(true);
        }
    }

    private async Task RefreshPreviewAsync()
    {
        if (previewing is not { } state)
        {
            return;
        }

        var next = state.Replan();
        if ((next.Rejection is not null) || !next.Preview!.HasChanges)
        {
            state.Answer.TrySetResult(true);
            return;
        }

        state.Plan = next;
        await ShowPreviewAsync(state).ConfigureAwait(true);
    }

    private Task ShowPreviewAsync(PreviewState state)
    {
        var lines = new List<string>(2);
        var moved = MovedTasks(state.Plan.Preview!);
        if (moved > 0)
        {
            lines.Add(CountText(static x => x.ChangePreviewFormat, moved));
        }

        var added = NewViolations(state.Plan.Preview!);
        if (added > 0)
        {
            lines.Add(CountText(static x => x.NewViolationsFormat, added));
        }

        return RunScriptAsync("showPreview", lines);
    }

    private string CountText(Func<GanttTexts, string?> select, int count)
    {
        var format = Gantt.EffectiveOptions.Text(CultureInfo.CurrentUICulture, select);
        return MusselGanttOptions.Fill(format.Length > 0 ? format : "{0}", count.ToString(CultureInfo.InvariantCulture));
    }

    private TentativeCells TentativeOf(GanttTask task, int row)
    {
        if ((ShownPreview is not { } preview) || (preview.Before.Find(task.Id) is not { } origin))
        {
            return TentativeCells.None;
        }

        var cells = origin.Start != task.Start ? TentativeCells.Start : TentativeCells.None;
        if (origin.Finish != task.Finish)
        {
            cells |= TentativeCells.Finish;
        }

        if (Math.Abs(preview.Before.GetDuration(task.Id) - snapshot.DurationAt(row)) > 1e-9)
        {
            cells |= TentativeCells.Duration;
        }

        return cells;
    }

    private BarRowData Tentative(GanttTask task, BarRowData data)
    {
        if ((ShownPreview is not { } preview) || (Moved(preview, task) is not { } origin))
        {
            return data;
        }

        var before = preview.Before;
        var row = before.RowOf(origin.Id);
        BarRowData shape;
        if (IsMark(before, origin, row))
        {
            var center = Place.Point(origin);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            shape = new BarRowData(string.Empty, origin.Kind == GanttTaskKind.Milestone ? BarShape.Diamond : BarShape.Dot, center - half, center + half, center - half)
            {
                Filled = origin.Progress >= 100
            };
        }
        else
        {
            var x1 = Place.Start(origin.Start);
            var x2 = Place.Finish(origin.Start, origin.Finish);
            shape = new BarRowData(string.Empty, BarShape.Bar, x1, x2, Geometry.DoneRight(before.WorkAt(row), origin, before.DurationAt(row), x1, x2, Place));
        }

        return data with
        {
            Tentative = true,
            Origin = shape with
            {
                Group = before.SizeAt(row) > 1,
                Manual = origin.Mode == GanttTaskMode.Manual,
                Progress = origin.Progress,
                Color = data.Color,
                Classes = "mussel-gantt-origin"
            }
        };
    }

    private sealed class PreviewState(CommitPlan plan, Func<CommitPlan> replan)
    {
        public CommitPlan Plan { get; set; } = plan;

        public Func<CommitPlan> Replan { get; } = replan;

        public TaskCompletionSource<bool> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
