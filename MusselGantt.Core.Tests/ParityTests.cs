namespace MusselGantt;

using MusselGantt.Internal;

public sealed class ParityTests
{
    [Fact]
    public void InheritedIndexMatchesARebuiltOne()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var versions = new List<GanttSnapshot>();
            for (var step = 0; step < 80; step++)
            {
                var before = gantt.Snapshot;
                Warm(before, random.Next(6));
                var (name, run) = random.Create(before);
                var written = RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run));

                Assert.True(written || ReferenceEquals(before, gantt.Snapshot), $"seed {seed}, step {step}: {name}");
                SnapshotAssert.IndexMatches(gantt.Snapshot, $"seed {seed}, step {step}: {name}");
                if (step % 8 == 0)
                {
                    versions.Add(gantt.Snapshot);
                }
            }

            for (var i = 0; i < versions.Count; i++)
            {
                SnapshotAssert.IndexMatches(versions[i], $"seed {seed}: the version of step {i * 8} after the last step");
            }
        }
    }

    [Fact]
    public void AVersionStaysWhenTheEditorGoesOn()
    {
        var editor = new SnapshotEditor(TestData.Create(TestData.Task("a", TestData.Nov(2), TestData.Nov(2))).Snapshot, null);
        editor.AddResource(new GanttResource { Id = "r" }, null);
        editor.Complete();
        var first = editor.Build(2);
        editor.AddResource(new GanttResource { Id = "s" }, null);
        editor.ReplaceTask(editor.Find("a")! with { Name = "renamed" });
        editor.AddTask(TestData.Task("b", TestData.Nov(3), TestData.Nov(3)), null);
        editor.Complete();
        var second = editor.Build(3);

        Assert.Equal(("a", false, true, false), (first.Find("a")!.Name, first.Contains("b"), first.FindResource("r") is not null, first.FindResource("s") is not null));
        Assert.Equal(("renamed", true, true, true), (second.Find("a")!.Name, second.Contains("b"), second.FindResource("r") is not null, second.FindResource("s") is not null));
        SnapshotAssert.IndexMatches(first, "first");
        SnapshotAssert.IndexMatches(second, "second");
    }

    [Fact]
    public void AReadScheduleGoesOnLikeTheOneItWasWrittenFrom()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var read = new Gantt();
            for (var step = 0; step < 60; step++)
            {
                if ((step % 20 == 0) && !read.LoadJson(gantt.ToJson()).IsEmpty)
                {
                    break;
                }

                SnapshotAssert.IndexMatches(read.Snapshot, $"seed {seed}, before step {step}");
                var (name, run) = random.Create(gantt.Snapshot);
                var context = $"seed {seed}, step {step}: {name}";
                Assert.True(RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run)) == RandomEdits.Try(() => read.Write(null, GanttChangeOrigin.Api, run)), context);
                SnapshotAssert.Same(gantt.Snapshot, read.Snapshot, context);
            }
        }
    }

    [Fact]
    public void RefusedWritesLeaveNothingInTheEditor()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var source = random.CreateGantt().Snapshot;
            for (var step = 0; step < 30; step++)
            {
                var edits = Enumerable.Range(0, 8).Select(_ => random.Create(source)).Where(static x => !x.Name.StartsWith("outdent", StringComparison.Ordinal) && !x.Name.StartsWith("predecessors", StringComparison.Ordinal)).ToArray();
                var editor = new SnapshotEditor(source, null);
                var accepted = edits.Where(x => RandomEdits.Try(() => x.Run(editor))).ToArray();
                var expected = new SnapshotEditor(source, null);
                foreach (var (_, run) in accepted)
                {
                    run(expected);
                }

                var context = $"seed {seed}, step {step}: {String.Join("; ", edits.Select(x => accepted.Contains(x) ? x.Name : $"{x.Name} (refused)"))}";
                var completed = RandomEdits.Try(editor.Complete);
                Assert.True(completed == RandomEdits.Try(expected.Complete), context);
                if (completed)
                {
                    var before = source;
                    source = editor.Build(before.Version + 1);
                    SnapshotAssert.Same(expected.Build(before.Version + 1), source, context);
                    SnapshotAssert.IndexMatches(source, context);
                }
            }
        }
    }

    [Fact]
    public void PushMatchesAFullCalculation()
    {
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new RandomEdits(seed);
            var source = random.CreateGantt().Snapshot;
            for (var step = 0; step < 80; step++)
            {
                var (name, run) = random.Create(source);
                var editor = new SnapshotEditor(source, null);
                if (!RandomEdits.Try(() => run(editor)))
                {
                    continue;
                }

                var edited = editor.Build(source.Version + 1);
                if (!RandomEdits.Try(editor.Complete))
                {
                    continue;
                }

                source = editor.Build(source.Version + 1);
                SnapshotAssert.SameLines(FullSchedule.Of(edited).Select(Describe), source.Tasks.Select(Describe), $"seed {seed}, step {step}: {name}");
            }
        }
    }

    [Fact]
    public void CycleChecksMatchASearchOfEveryPath()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 30; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                var snapshot = gantt.Snapshot;
                var replacing = (step % 2 == 0) && !snapshot.Dependencies.IsEmpty ? snapshot.Dependencies[random.Next(snapshot.Dependencies.Length)].Key : (GanttDependencyKey?)null;
                var paths = new SchedulePaths(snapshot, replacing, []);
                var fixedId = snapshot.Tasks[random.Next(snapshot.Tasks.Length)].Id;
                foreach (var forward in new[] { true, false })
                {
                    var refused = DependencyRules.Unconnectable(snapshot, fixedId, forward, replacing);
                    foreach (var task in snapshot.Tasks)
                    {
                        var candidate = forward ? TestData.Link(fixedId, task.Id) : TestData.Link(task.Id, fixedId);
                        var cycle = paths.Reaches($"in {candidate.SuccessorId}", $"out {candidate.PredecessorId}");
                        var checkedKind = DependencyRules.Check(snapshot, candidate, replacing, static x => x)?.Kind;

                        Assert.True(!cycle || refused.ContainsKey(task.Id));
                        Assert.Equal(checkedKind, refused.TryGetValue(task.Id, out var kind) ? kind : null);
                        Assert.Equal(cycle && (checkedKind is not (GanttReasonKind.SelfOrFamily or GanttReasonKind.Duplicate)), checkedKind == GanttReasonKind.Cycle);
                    }
                }
            }
        }
    }

    [Fact]
    public void MoveChecksMatchASearchOfEveryPath()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 30; step++)
            {
                RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                var snapshot = gantt.Snapshot;
                string[] picked = [.. Enumerable.Range(0, 1 + random.Next(3)).Select(_ => random.Pick(snapshot.Tasks).Id).Distinct()];
                string[] roots = [.. picked.Where(x => !snapshot.GetAncestors(x).Any(y => picked.Contains(y.Id)))];
                string[] family = [.. roots, .. roots.SelectMany(x => snapshot.GetDescendants(x)).Select(static x => x.Id)];
                var paths = new SchedulePaths(snapshot, null, roots);
                var check = new MoveCheck(snapshot, roots);
                foreach (var parent in snapshot.Tasks)
                {
                    var cycle = roots.Any(x => paths.Reaches($"in {x}", $"in {parent.Id}") || paths.Reaches($"out {parent.Id}", $"out {x}"));
                    GanttReasonKind? expected = family.Contains(parent.Id) ? GanttReasonKind.SelfOrFamily : cycle ? GanttReasonKind.Cycle : null;
                    var group = (parent.Kind != GanttTaskKind.Milestone) && !snapshot.GetPredecessors(parent.Id).Any(static x => SnapshotEditor.IsFinishBound(x.Type));
                    var context = $"seed {seed}, step {step}: {String.Join(", ", roots)} under {parent.Id}";

                    Assert.True(expected == check.Check(parent.Id, static x => x)?.Kind, context);
                    Assert.True(((expected is null) && group) == RandomEdits.Try(() => new SnapshotEditor(snapshot, null).MoveTasks(roots, parent.Id, null)), context);
                }
            }
        }
    }

    [Fact]
    public void WritesInAnUpdateMatchTheSameWritesOneByOne()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var other = new Gantt(gantt.Snapshot);
            GanttChangedEventArgs? changes = null;
            gantt.Changed += (_, e) => changes = e;
            for (var step = 0; step < 15; step++)
            {
                var before = gantt.Snapshot;
                var context = $"seed {seed}, step {step}";
                var count = step == 7 ? 120 : 6;
                var read = new List<(GanttSnapshot Expected, GanttSnapshot Actual)>();
                changes = null;
                using (gantt.BeginUpdate())
                {
                    for (var i = 0; i < count; i++)
                    {
                        var (name, run) = random.Create(other.Snapshot);
                        context = $"{context}; {name}";
                        Assert.True(RandomEdits.Try(() => other.Write(null, GanttChangeOrigin.Api, run)) == RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run)), context);
                        if ((count == 6) && (random.Next(4) == 0))
                        {
                            read.Add((other.Snapshot, gantt.Snapshot));
                        }
                    }
                }

                foreach (var (expected, actual) in read.Append((other.Snapshot, gantt.Snapshot)))
                {
                    SnapshotAssert.Same(expected, actual, context);
                    SnapshotAssert.IndexMatches(actual, context);
                }

                AssertChanges(before, gantt.Snapshot, changes, context);
            }
        }
    }

    [Fact]
    public void RanksHoldWithoutRoomBetweenThem()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var source = random.CreateGantt().Snapshot;
            for (var step = 0; step < 40; step++)
            {
                var context = $"seed {seed}, step {step}";
                var expected = new SnapshotEditor(source, null);
                var editor = new SnapshotEditor(Squeezed(source, random), null);
                for (var i = 0; i < 3; i++)
                {
                    var (name, run) = random.Create(source);
                    context = $"{context}; {name}";
                    Assert.True(RandomEdits.Try(() => run(expected)) == RandomEdits.Try(() => run(editor)), context);
                }

                var completed = RandomEdits.Try(expected.Complete);
                Assert.True(completed == RandomEdits.Try(editor.Complete), context);
                if (completed)
                {
                    var before = source;
                    source = editor.Build(before.Version + 1);
                    SnapshotAssert.Same(expected.Build(before.Version + 1), source, context);
                    SnapshotAssert.RanksMatch(source.Index.Tasks, context);
                }
            }
        }
    }

    [Fact]
    public void WritesTouchOnlyTheTasksTheyChange()
    {
        var gantt = TestData.Unscheduled(
            Enumerable.Range(0, 20).SelectMany(static x => Enumerable.Range(0, 50).Select(i => TestData.Task($"{x}.{i}", TestData.Nov(2), TestData.Nov(2), $"g{x}")).Prepend(TestData.Task($"g{x}", TestData.Nov(2), TestData.Nov(2)))),
            Enumerable.Range(0, 20).SelectMany(static x => Enumerable.Range(0, 40).Select(i => TestData.Link($"{x}.{i}", $"{x}.{i + 10}"))));
        gantt.Reschedule();
        var writes = new List<(string Name, Action Run)>
        {
            ("finish", () => gantt.SetFinish("3.7", TestData.F(TestData.Nov(3)))),
            ("name", () => gantt.Replace(gantt.Find("4.20")! with { Name = "x" })),
            ("add", () => gantt.Add(TestData.Task("a", TestData.Nov(2), TestData.Nov(2), "g5"), "5.10")),
            ("add a group", () => gantt.Add(TestData.Task("b", TestData.Nov(2), TestData.Nov(2)), "g8")),
            ("indent", () => gantt.Indent("b")),
            ("add a subtask", () => gantt.Add(TestData.Task("c", TestData.Nov(2), TestData.Nov(2), "a"))),
            ("connect", () => gantt.Connect(TestData.Link("c", "6.0"))),
            ("move", () => gantt.Move("a", "b")),
            ("outdent", () => gantt.Outdent("c")),
            ("disconnect", () => gantt.Disconnect("c", "6.0")),
            ("delete", () => gantt.Delete(["b", "5.45"]))
        };
        string[] names = [.. writes.Select(static x => x.Name)];
        writes.AddRange(names.Reverse().Select(x => ($"undo {x}", (Action)gantt.Undo)));
        writes.AddRange(names.Select(x => ($"redo {x}", (Action)gantt.Redo)));
        foreach (var (name, run) in writes)
        {
            var before = gantt.Snapshot;
            run();

            Assert.True(gantt.Snapshot.Index.Tasks.IsRanked, name);
            Assert.InRange(gantt.Snapshot.DifferingFrom(before)!.Count, 1, 20);
        }
    }

    [Fact]
    public void UndoPassesTheVersionThatTakesBackTheNumbersOfDeletedTasks()
    {
        var random = new RandomEdits(1);
        var gantt = random.CreateGantt();
        var versions = new List<GanttSnapshot> { gantt.Snapshot };
        var last = 2000;
        for (var step = 0; step < last; step++)
        {
            var numbers = gantt.Snapshot.Index.Tasks.Numbers;
            gantt.Add(TestData.Task($"x{step}", TestData.Nov(2), TestData.Nov(3), random.Pick(gantt.Snapshot.Tasks).ParentId));
            versions.Add(gantt.Snapshot);
            gantt.Delete([$"x{step}"]);
            versions.Add(gantt.Snapshot);
            last = (last == 2000) && !ReferenceEquals(numbers, gantt.Snapshot.Index.Tasks.Numbers) ? step + 20 : last;
        }

        Assert.InRange(last, 1000, 1100);
        Assert.InRange(gantt.Snapshot.Index.Tasks.Numbers.Count, 1, 60);
        for (var position = versions.Count - 1; position > versions.Count - 80; position--)
        {
            SnapshotAssert.Same(versions[position], gantt.Snapshot, $"undo to {position}");
            SnapshotAssert.IndexMatches(gantt.Snapshot, $"undo to {position}");
            gantt.Undo();
        }
    }

    private static void AssertChanges(GanttSnapshot before, GanttSnapshot after, GanttChangedEventArgs? changes, string context)
    {
        Assert.True((changes is null) == SnapshotContent.Same(before, after), context);
        if (changes is null)
        {
            return;
        }

        string[] old = [.. before.Tasks.Select(static x => x.Id)];
        string[] current = [.. after.Tasks.Select(static x => x.Id)];
        SnapshotAssert.SameLines(current.Except(old).Order(StringComparer.Ordinal), changes.AddedTasks.Order(StringComparer.Ordinal), context);
        SnapshotAssert.SameLines(old.Except(current).Order(StringComparer.Ordinal), changes.DeletedTasks.Order(StringComparer.Ordinal), context);
        SnapshotAssert.SameLines(
            old.Intersect(current).Where(x => !SnapshotContent.Same(before.Find(x)!, after.Find(x)!)).Order(StringComparer.Ordinal),
            changes.UpdatedTasks.Where(x => (changes.GetTaskChanges(x) != GanttChangeParts.Order) || !SnapshotContent.Same(before.Find(x)!, after.Find(x)!)).Order(StringComparer.Ordinal),
            context);
        SnapshotAssert.SameLines(
            [.. after.Dependencies.Except(before.Dependencies).Select(static x => x.ToString()).Order(StringComparer.Ordinal)],
            [.. changes.AddedDependencies.Concat(changes.UpdatedDependencies.Where(x => changes.GetDependencyChanges(x) != GanttChangeParts.Order)).Select(x => after.FindDependency(x.PredecessorId, x.SuccessorId)!.ToString()).Order(StringComparer.Ordinal)],
            context);
        SnapshotAssert.SameLines(
            [.. before.Dependencies.Select(static x => x.Key).Except(after.Dependencies.Select(static x => x.Key)).Select(static x => x.ToString()).Order(StringComparer.Ordinal)],
            [.. changes.DeletedDependencies.Select(static x => x.ToString()).Order(StringComparer.Ordinal)],
            context);
    }

    private static GanttSnapshot Squeezed(GanttSnapshot source, RandomEdits random)
    {
        var tasks = source.Index.Tasks.Fork();
        if (!tasks.IsRanked)
        {
            TaskGraph.Arrange(tasks);
        }

        var graph = new TaskGraph(tasks);
        int[] nodes = [.. tasks.Subtree(TaskTable.Root).Skip(1).SelectMany(x => (int[])[TaskGraph.In(x), graph.Out(x)]).Distinct().OrderBy(graph.RankOf)];
        var label = random.Next(2) == 0 ? 0 : Int64.MaxValue - (3 * nodes.Length);
        foreach (var node in nodes)
        {
            label += random.Next(3);
            var rank = new Rank(label, tasks.NextSerial());
            var task = tasks.Edit(TaskGraph.SlotOf(node));
            (task.In, task.Out) = TaskGraph.IsOut(node) ? (task.In, rank) : (rank, task.Out);
        }

        var index = new SnapshotIndex(tasks, source.Index.Rows, source.Index.Links, source.Index.Resources, source.CalendarIndex);
        return new GanttSnapshot(source.Version, source.Tasks, source.Dependencies, source.Resources, source.CalendarIndex, source.StatusDate, index);
    }

    private static void Warm(GanttSnapshot snapshot, int kind)
    {
        switch (kind)
        {
            case 0:
                _ = snapshot.Violations;
                break;
            case 1:
                _ = snapshot.GetAssignedTasks("r0");
                break;
            case 2:
                _ = snapshot.Index.Links.Links.Count(snapshot.IsViolated);
                _ = snapshot.GetAssignedTasks("r1");
                break;
            case 3:
                _ = snapshot.Violations;
                _ = snapshot.GetAssignedTasks("r0");
                break;
        }
    }

    private static string Describe(GanttTask task) => $"{task.Id} {task.Start:s} {task.Finish:s} {task.Progress}";
}
