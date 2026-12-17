namespace MusselGantt.Internal;

using System.Text.Json.Serialization.Metadata;

internal sealed class GanttHistory
{
    private readonly List<HistoryStep> undo = [];

    private readonly List<HistoryStep> redo = [];

    private int stamp;

    public int Limit { get; set => field = Trim(value); } = 100;

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }

    public void Add(GanttSnapshot before, GanttSnapshot after, ChangeSet changes, GanttHistoryMode mode, JsonTypeInfo? dataType)
    {
        switch (mode)
        {
            case GanttHistoryMode.Skip:
                stamp++;
                DropVoid(after, dataType);
                break;
            case GanttHistoryMode.Merge when (undo.Count > 0) && (redo.Count == 0):
                var last = Take(undo);
                var undone = new HistoryPatch(last, before, true, dataType).Run();
                Put(undo, undone is null
                    ? HistoryStep.Of(before, after, last.Targets.Concat(changes.Targets), changes)
                    : HistoryStep.Of(undone.After, after, last.Targets.Concat(changes.Targets), undone.Changes, changes));
                DropVoid(after, dataType);
                break;
            default:
                redo.Clear();
                Put(undo, HistoryStep.Of(before, after, changes.Targets, changes));
                Trim(Limit);
                break;
        }
    }

    public void Rename(IRenaming renaming)
    {
        if (!Rename(undo, renaming) || !Rename(redo, renaming))
        {
            Clear();
        }
    }

    public GanttPreview? Undo(GanttSnapshot source, JsonTypeInfo? dataType)
    {
        var (step, result) = Run(undo, source, true, dataType);
        if (result is not null)
        {
            Put(redo, HistoryStep.Of(result.After, source, step!.Targets, result.Changes));
            DropVoid(result.After, dataType);
        }

        return result;
    }

    public GanttPreview? Redo(GanttSnapshot source, JsonTypeInfo? dataType)
    {
        var (step, result) = Run(redo, source, false, dataType);
        if (result is not null)
        {
            Put(undo, HistoryStep.Of(source, result.After, step!.Targets, result.Changes));
            Trim(Limit);
            DropVoid(result.After, dataType);
        }

        return result;
    }

    private static HistoryStep Take(List<HistoryStep> steps)
    {
        var step = steps[^1];
        steps.RemoveAt(steps.Count - 1);
        return step;
    }

    private static (HistoryStep? Step, GanttPreview? Result) Run(List<HistoryStep> steps, GanttSnapshot source, bool undo, JsonTypeInfo? dataType)
    {
        HistoryStep? step = null;
        GanttPreview? result = null;
        while ((result is null) && (steps.Count > 0))
        {
            step = Take(steps);
            result = new HistoryPatch(step, source, undo, dataType).Run();
        }

        return (step, result);
    }

    private static bool Rename(List<HistoryStep> steps, IRenaming renaming)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            if (renaming.Map(steps[i]) is not { } step)
            {
                return false;
            }

            steps[i] = step;
        }

        return true;
    }

    private void Put(List<HistoryStep> steps, HistoryStep? step)
    {
        if (step is not null)
        {
            step.Stamp = stamp;
            steps.Add(step);
        }
    }

    private void DropVoid(GanttSnapshot current, JsonTypeInfo? dataType)
    {
        DropVoid(undo, current, true, dataType);
        DropVoid(redo, current, false, dataType);
    }

    private void DropVoid(List<HistoryStep> steps, GanttSnapshot current, bool isUndo, JsonTypeInfo? dataType)
    {
        while ((steps.Count > 0) && (steps[^1].Stamp != stamp))
        {
            if (new HistoryPatch(steps[^1], current, isUndo, dataType).HasEffect())
            {
                steps[^1].Stamp = stamp;
                return;
            }

            steps.RemoveAt(steps.Count - 1);
        }
    }

    private int Trim(int limit)
    {
        var count = Math.Max(limit, 0);
        if (undo.Count > count)
        {
            undo.RemoveRange(0, undo.Count - count);
        }

        return limit;
    }
}
