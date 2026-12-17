namespace MusselGantt;

using MusselGantt.Internal;

internal static class SnapshotAssert
{
    public static void Same(GanttSnapshot expected, GanttSnapshot actual, string context)
    {
        SameLines(Items(expected), Items(actual), context);
        Assert.True(SnapshotContent.Same(expected, actual), context);
    }

    public static void SameLines(IEnumerable<string> expected, IEnumerable<string> actual, string context)
    {
        string[] x = [.. expected];
        string[] y = [.. actual];
        if (!x.SequenceEqual(y, StringComparer.Ordinal))
        {
            Assert.Fail($"{context}\n{String.Join("\n", x.Zip(y).Where(static pair => pair.First != pair.Second).Take(5).Select(static pair => $"- {pair.First}\n+ {pair.Second}"))}\n{x.Length} and {y.Length} lines");
        }
    }

    public static void IndexMatches(GanttSnapshot actual, string context)
    {
        var expected = new GanttSnapshot(actual.Version, actual.Tasks, actual.Dependencies, actual.Resources, actual.CalendarIndex, actual.StatusDate);
        SameLines(Describe(expected), Describe(actual), context);
        for (var row = 0; row < actual.Tasks.Length; row++)
        {
            Assert.Same(expected.WorkAt(row), actual.WorkAt(row));
        }

        RanksMatch(actual.Index.Tasks, context);
    }

    public static void RanksMatch(TaskTable tasks, string context)
    {
        if (!tasks.IsRanked)
        {
            return;
        }

        var graph = new TaskGraph(tasks);
        foreach (var slot in tasks.Subtree(TaskTable.Root).Skip(1))
        {
            foreach (var node in new[] { TaskGraph.In(slot), graph.Out(slot) })
            {
                for (var i = 0; i < graph.NextCount(node); i++)
                {
                    var next = graph.Next(node, i);
                    Assert.True((next < 0) || (graph.RankOf(node) < graph.RankOf(next)), $"{context}: {tasks[slot].Task.Id} is not before {(next < 0 ? null : tasks[TaskGraph.SlotOf(next)].Task.Id)}.");
                }
            }
        }
    }

    private static IEnumerable<string> Items(GanttSnapshot snapshot) =>
        snapshot.Tasks.Select(static x => $"{x with { Assignments = [] }} {Join(x.Assignments.Select(static a => a.ToString()))}")
            .Concat(snapshot.Dependencies.Select(static x => x.ToString()))
            .Concat(snapshot.Resources.Select(static x => x.ToString()))
            .Append($"{snapshot.Calendar.Id} {Join(snapshot.Calendars.Select(static x => x.Id))} {snapshot.StatusDate:s}");

    private static List<string> Describe(GanttSnapshot snapshot)
    {
        var lines = new List<string>
        {
            $"{snapshot.Start:s} {snapshot.Finish:s} {snapshot.Progress} {Join(snapshot.TopLevel.Select(static x => x.Id))}",
            Join(snapshot.Violations.Select(Describe))
        };
        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            var id = snapshot.Tasks[row].Id;
            var node = snapshot.Index.Tasks.Find(id)!;
            lines.Add($"{id} {snapshot.RowOf(id)} {ReferenceEquals(snapshot.Find(id), snapshot.Tasks[row])} {snapshot.ParentAt(row)} {snapshot.LevelAt(row)} {snapshot.SizeAt(row)} {snapshot.PositionAt(row)}/{snapshot.SiblingCountAt(row)} {snapshot.GetWbsNumber(id)} {snapshot.FindByWbsNumber(snapshot.GetWbsNumber(id)!)?.Id}");
            lines.Add($"{id} {node.Totals} {(node.IsGroup ? node.Span : default)} {snapshot.GetDuration(id)}");
            lines.Add($"{id} {Join(snapshot.GetChildren(id).Select(static x => x.Id))} {Join(snapshot.GetAncestors(id).Select(static x => x.Id))} {Join(snapshot.GetDescendants(id).Select(static x => x.Id))}");
            lines.Add($"{id} {Join(snapshot.GetPredecessors(id).Select(static x => x.ToString()))} {Join(snapshot.GetSuccessors(id).Select(static x => x.ToString()))}");
            lines.Add($"{id} {Join(snapshot.GetTaskViolations(id).Select(Describe))}");
        }

        lines.AddRange(snapshot.Index.Links.Links.Select((x, i) => $"{x.Dependency} {snapshot.IsViolated(x)} {ReferenceEquals(x.Dependency, snapshot.Dependencies[i])} {ReferenceEquals(x, snapshot.Index.Tasks.LinkOf(x.Dependency.Key))}"));
        foreach (var resource in snapshot.Resources)
        {
            lines.Add($"{resource} {Join(snapshot.GetAssignedTasks(resource.Id).Select(static x => x.Id))} {Join(snapshot.AssignedRowsOf(resource.Id).Select(static x => x.ToString()))} {Join(snapshot.GetChildResources(resource.Id).Select(static x => x.Id))}");
        }

        return lines;
    }

    private static string Describe(GanttViolation violation) => $"{violation.TaskId} {violation.End} {violation.Required:s} {violation.Dependency} {violation.Constraint}";

    private static string Join(IEnumerable<string> items) => $"[{String.Join(", ", items)}]";
}
