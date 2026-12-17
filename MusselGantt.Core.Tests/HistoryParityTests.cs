namespace MusselGantt;

using MusselGantt.Internal;

public sealed class HistoryParityTests
{
    private static readonly GanttWriteOptions Merge = new() { History = GanttHistoryMode.Merge };

    private static readonly GanttWriteOptions Skip = new() { History = GanttHistoryMode.Skip };

    [Fact]
    public void UndoAndRedoReturnToTheVersionsOfTheSteps()
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var versions = new List<GanttSnapshot> { gantt.Snapshot };
            var position = 0;
            var names = new List<string> { string.Empty };
            for (var step = 0; step < 80; step++)
            {
                var context = $"seed {seed}, step {step}";
                var kind = random.Next(10);
                var before = gantt.Snapshot;
                if ((kind < 3) && (position > 0))
                {
                    gantt.Undo();
                    context = $"{context}: undo {names[position]}";
                    position--;
                }
                else if ((kind < 5) && (position < versions.Count - 1))
                {
                    gantt.Redo();
                    position++;
                    context = $"{context}: redo {names[position]}";
                }
                else
                {
                    var merges = (kind == 9) && (position > 0) && (position == versions.Count - 1);
                    var name = Write(random, gantt, merges ? Merge : null, kind == 8 ? 4 : 1);
                    context = $"{context}: {(merges ? "merge" : "write")} {name}";
                    if (!SnapshotContent.Same(before, gantt.Snapshot))
                    {
                        position += merges ? 0 : 1;
                        versions.RemoveRange(position, versions.Count - position);
                        versions.Add(gantt.Snapshot);
                        names.RemoveRange(position, names.Count - position);
                        names.Add(name);
                        if (merges && SnapshotContent.Same(versions[position - 1], gantt.Snapshot))
                        {
                            names.RemoveAt(position);
                            versions.RemoveAt(position--);
                        }
                    }
                }

                SnapshotAssert.Same(versions[position], gantt.Snapshot, context);
                SnapshotAssert.IndexMatches(gantt.Snapshot, context);
                Assert.Equal((position > 0, position < versions.Count - 1), (gantt.CanUndo, gantt.CanRedo));
            }
        }
    }

    [Fact]
    public void UndoAndRedoPassSkippedChanges()
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 80; step++)
            {
                var before = gantt.Snapshot;
                var kind = random.Next(10);
                string name;
                if ((kind < 3) && gantt.CanUndo)
                {
                    name = "undo";
                    gantt.Undo();
                    Assert.False(SnapshotContent.Same(before, gantt.Snapshot), $"seed {seed}, step {step}: an undo that changes nothing.");
                }
                else if ((kind < 5) && gantt.CanRedo)
                {
                    name = "redo";
                    gantt.Redo();
                    Assert.False(SnapshotContent.Same(before, gantt.Snapshot), $"seed {seed}, step {step}: a redo that changes nothing.");
                }
                else
                {
                    name = Write(random, gantt, kind < 8 ? Skip : kind == 8 ? Merge : null, 1);
                }

                SnapshotAssert.IndexMatches(gantt.Snapshot, $"seed {seed}, step {step}: {name}");
                Assert.All(gantt.Snapshot.Tasks, x => Assert.True(x.Finish >= x.Start));
            }
        }
    }

    [Fact]
    public void UndoAfterSkippedChangesUndoesOnlyTheStep()
    {
        for (var seed = 1; seed <= 100; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var source = gantt.Snapshot;
            var name = Write(random, gantt, null, 1);
            if (!gantt.CanUndo)
            {
                continue;
            }

            var written = gantt.Snapshot;
            using (gantt.BeginUpdate(Skip))
            {
                foreach (var task in written.Tasks)
                {
                    gantt.Replace(task with { Notes = "Changed" });
                }
            }

            var changed = gantt.Snapshot;
            gantt.Undo();

            var expected = source.Tasks.Select(x => written.Contains(x.Id) ? x with { Notes = "Changed" } : x);
            SnapshotAssert.Same(
                new GanttSnapshot(0, [.. expected], source.Dependencies, source.Resources, source.CalendarIndex, source.StatusDate),
                gantt.Snapshot,
                $"seed {seed}: undo {name}");
            gantt.Redo();
            SnapshotAssert.Same(changed, gantt.Snapshot, $"seed {seed}: redo {name}");
        }
    }

    [Fact]
    public void RenamedStepsReturnToTheRenamedVersions()
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var versions = new List<GanttSnapshot> { gantt.Snapshot };
            for (var step = 0; step < 12; step++)
            {
                var before = gantt.Snapshot;
                Write(random, gantt, null, 1);
                if (!SnapshotContent.Same(before, gantt.Snapshot))
                {
                    versions.Add(gantt.Snapshot);
                }
            }

            var taskId = gantt.Snapshot.Tasks[random.Next(gantt.Snapshot.Tasks.Length)].Id;
            var resourceId = gantt.Snapshot.Resources.IsEmpty ? null : gantt.Snapshot.Resources[0].Id;
            gantt.RenameTask(taskId, "renamed task");
            if (resourceId is not null)
            {
                gantt.RenameResource(resourceId, "renamed resource");
            }

            SnapshotAssert.IndexMatches(gantt.Snapshot, $"seed {seed}");
            for (var position = versions.Count - 1; position >= 0; position--)
            {
                SnapshotAssert.Same(Renamed(versions[position], taskId, resourceId), gantt.Snapshot, $"seed {seed}, undo to {position}");
                SnapshotAssert.IndexMatches(gantt.Snapshot, $"seed {seed}, undo to {position}");
                gantt.Undo();
            }

            for (var position = 0; position < versions.Count; position++)
            {
                SnapshotAssert.Same(Renamed(versions[position], taskId, resourceId), gantt.Snapshot, $"seed {seed}, redo to {position}");
                gantt.Redo();
            }
        }
    }

    private static string Write(RandomEdits random, Gantt gantt, GanttWriteOptions? options, int count)
    {
        var names = new List<string>();
        using (count > 1 ? gantt.BeginUpdate(options) : null)
        {
            for (var i = 0; i < count; i++)
            {
                var (name, run) = random.Create(gantt.Snapshot);
                names.Add(RandomEdits.Try(() => gantt.Write(options, GanttChangeOrigin.Api, run)) ? name : $"{name} (refused)");
            }
        }

        return String.Join("; ", names);
    }

    private static GanttSnapshot Renamed(GanttSnapshot source, string taskId, string? resourceId) =>
        new(
            source.Version,
            [
                .. source.Tasks.Select(x => x with
                {
                    Id = x.Id == taskId ? "renamed task" : x.Id,
                    ParentId = x.ParentId == taskId ? "renamed task" : x.ParentId,
                    Assignments = [.. x.Assignments.Select(a => a with { ResourceId = a.ResourceId == resourceId ? "renamed resource" : a.ResourceId })]
                })
            ],
            [.. source.Dependencies.Select(x => x with { PredecessorId = x.PredecessorId == taskId ? "renamed task" : x.PredecessorId, SuccessorId = x.SuccessorId == taskId ? "renamed task" : x.SuccessorId })],
            [.. source.Resources.Select(x => x with { Id = x.Id == resourceId ? "renamed resource" : x.Id, ParentId = (x.ParentId is not null) && (x.ParentId == resourceId) ? "renamed resource" : x.ParentId })],
            source.CalendarIndex,
            source.StatusDate);
}
