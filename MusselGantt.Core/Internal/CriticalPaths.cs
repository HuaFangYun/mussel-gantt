namespace MusselGantt.Internal;

internal static class CriticalPaths
{
    public static GanttCriticalPath Find(GanttSnapshot snapshot, int slackLimit, bool multiple)
    {
        var index = new CriticalIndex(new CriticalOptions(slackLimit, multiple));
        index.MoveTo(snapshot);
        int[] slots = [.. snapshot.Index.Rows.Slots];
        return new GanttCriticalPath
        {
            Tasks = [.. slots.Where(x => index.StateOf(x).IsCritical).Select(x => snapshot.Index.Tasks[x].Task)],
            Dependencies = [.. snapshot.Index.Links.Links.Where(x => (x.From >= 0) && (x.To >= 0) && index.IsCritical(x)).Select(static x => x.Dependency)],
            Snapshot = snapshot,
            Slack = [.. slots.Select(x => index.StateOf(x).Slack)],
            LateFinish = [.. slots.Select(index.LateFinishOf)]
        };
    }
}
