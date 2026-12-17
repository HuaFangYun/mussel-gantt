namespace MusselGantt;

using MusselGantt.Internal;

public sealed class RowParityTests
{
    private static readonly GanttColorMode[] Modes = [GanttColorMode.Group, GanttColorMode.Group, GanttColorMode.Task, GanttColorMode.Resource];

    [Theory]
    [InlineData(40, 24, 80)]
    [InlineData(4, 320, 60)]
    public void InheritedRowsLinesAndColorsMatchRebuiltOnes(int seeds, int size, int steps)
    {
        for (var seed = 1; seed <= seeds; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt(size);
            var options = CreateOptions(random, gantt.Snapshot);
            var coloring = CreateColoring(random);
            var layout = new RowLayout(gantt.Snapshot, options);
            var colors = new GanttColors(gantt.Snapshot, coloring);
            for (var step = 0; step < steps; step++)
            {
                var context = $"seed {seed}, step {step}:";
                if (random.Next(12) == 0)
                {
                    options = CreateOptions(random, gantt.Snapshot);
                    coloring = CreateColoring(random);
                }

                for (var count = random.Next(3); count >= 0; count--)
                {
                    context = $"{context} {Write(random, gantt)};";
                }

                var snapshot = gantt.Snapshot;
                var differing = snapshot.DifferingFrom(layout.Snapshot);
                var next = layout.After(snapshot, options, differing);
                var nextColors = colors.After(snapshot, coloring, differing);

                AssertSame(Describe(new RowLayout(snapshot, options)), Describe(next), context);
                AssertSame(Walk(snapshot, options), options.ByResource ? Walk(snapshot, options) : Rows(next), context);
                AssertSame(ColorsOf(snapshot, coloring), snapshot.Tasks.Select((x, row) => $"{x.Id} {nextColors.At(row)}"), context);
                Assert.Equal(snapshot.GetResourceColors(coloring.PaletteSize), nextColors.Resources);
                Assert.True(Shown(layout).SequenceEqual(Shown(next), StringComparer.Ordinal) == next.SameRows(layout), context);
                layout = next;
                colors = nextColors;
            }
        }
    }

    [Fact]
    public void PreviewCountsMatchAComparisonOfEveryTask()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            for (var step = 0; step < 80; step++)
            {
                var (name, run) = random.Create(gantt.Snapshot);
                GanttPreview? preview = null;
                if (!RandomEdits.Try(() => preview = gantt.Preview(run)))
                {
                    continue;
                }

                var (before, after) = (preview!.Before, preview.After);
                var moved = after.Tasks.Count(x => !after.HasChildren(x.Id) && (before.Find(x.Id) is { } origin) && ((origin.Start != x.Start) || (origin.Finish != x.Finish)));
                var known = before.Violations.Select(Key).ToHashSet();

                Assert.True(moved == MusselGanttView.MovedTasks(preview), $"seed {seed}, step {step}: {name}");
                Assert.True(after.Violations.Count(x => !known.Contains(Key(x))) == MusselGanttView.NewViolations(preview), $"seed {seed}, step {step}: {name}");
                gantt.Apply(preview, null, GanttChangeOrigin.Api);
            }
        }
    }

    private static (string TaskId, GanttTaskEnd End, GanttDependencyKey? Dependency) Key(GanttViolation violation) => (violation.TaskId, violation.End, violation.Dependency?.Key);

    private static RowOptions CreateOptions(RandomEdits random, GanttSnapshot snapshot)
    {
        var byResource = random.Next(4) == 0;
        string[] tasks = [.. snapshot.Tasks.Select(static x => x.Id)];
        return new RowOptions(Some(random, byResource ? snapshot.Resources.Select(static x => x.Id) : tasks, 4))
        {
            Filtered = random.Next(3) == 0 ? Some(random, tasks, 2) : null,
            Total = random.Next(2) == 0,
            Empty = !byResource && (random.Next(2) == 0),
            ByResource = byResource,
            Hourly = random.Next(2) == 0
        };
    }

    private static ColorOptions CreateColoring(RandomEdits random) => new(random.Pick(Modes), random.Next(3), 1 + random.Next(5));

    private static HashSet<string> Some(RandomEdits random, IEnumerable<string> ids, int part) => [.. ids.Where(_ => random.Next(part) == 0)];

    internal static string Write(RandomEdits random, Gantt gantt)
    {
        switch (random.Next(24))
        {
            case 0 or 1:
                gantt.Undo();
                return "undo";
            case 2 or 3:
                gantt.Redo();
                return "redo";
            case 4 when !gantt.Snapshot.Tasks.IsEmpty:
                var id = random.Pick(gantt.Snapshot.Tasks).Id;
                return RandomEdits.Try(() => gantt.RenameTask(id, $"{id}'")) ? $"rename {id}" : $"rename {id} (refused)";
            default:
                var (name, run) = random.Create(gantt.Snapshot);
                return RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run)) ? name : $"{name} (refused)";
        }
    }

    private static void AssertSame(IEnumerable<string> expected, IEnumerable<string> actual, string context)
    {
        string[] x = [.. expected];
        string[] y = [.. actual];
        if (!x.SequenceEqual(y, StringComparer.Ordinal))
        {
            Assert.Fail($"{context}\n{String.Join("\n", x.Zip(y).Where(static pair => pair.First != pair.Second).Take(5).Select(static pair => $"- {pair.First}\n+ {pair.Second}"))}\n{x.Length} and {y.Length} lines");
        }
    }

    private static IEnumerable<string> Walk(GanttSnapshot snapshot, RowOptions options)
    {
        var rows = new List<int>();
        var anchors = new int[snapshot.Tasks.Length];
        if (options.Total)
        {
            rows.Add(RowLayout.TotalRow);
        }

        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            var task = snapshot.Tasks[row];
            var hidden = (options.Filtered is { } filtered) && snapshot.GetDescendants(task.Id).Append(task).All(x => filtered.Contains(x.Id));
            var fold = snapshot.GetAncestors(task.Id).LastOrDefault(x => options.Collapsed.Contains(x.Id));
            anchors[row] = hidden ? -1 : fold is null ? rows.Count : anchors[snapshot.RowOf(fold.Id)];
            if (!hidden && (fold is null))
            {
                rows.Add(row);
            }
        }

        if (options.Empty)
        {
            rows.Add(RowLayout.EmptyRow);
        }

        var links = snapshot.Dependencies
            .Select(x => (Link: x, From: anchors[snapshot.RowOf(x.PredecessorId)], To: anchors[snapshot.RowOf(x.SuccessorId)]))
            .Where(static x => (x.From >= 0) && (x.To >= 0) && (x.From != x.To))
            .ToList();
        yield return String.Join(" ", rows);
        yield return String.Join(" ", anchors);
        yield return $"{anchors.Count(static x => x < 0)} hidden, {links.Count} lines";
        foreach (var task in snapshot.Tasks)
        {
            yield return $"{task.Id} {snapshot.GetDescendants(task.Id).Any(x => !(options.Filtered?.Contains(x.Id) ?? false))}";
        }

        foreach (var index in Enumerable.Range(0, rows.Count + 1))
        {
            yield return $"{index}: {String.Join(", ", links.Where(x => Math.Min(x.From, x.To) == index).Select(static x => x.Link))}";
            yield return $"{index}: {String.Join(", ", links.Where(x => (Math.Min(x.From, x.To) < index) && (Math.Max(x.From, x.To) >= index)).Select(static x => x.Link.ToString()).Order(StringComparer.Ordinal))}";
        }
    }

    private static IEnumerable<string> Rows(RowLayout layout)
    {
        yield return String.Join(" ", Enumerable.Range(0, layout.Count).Select(x => layout[x]));
        yield return String.Join(" ", Enumerable.Range(0, layout.Snapshot.Tasks.Length).Select(layout.AnchorOf));
        yield return $"{layout.FilteredCount} hidden, {layout.LinkCount} lines";
        for (var row = 0; row < layout.Snapshot.Tasks.Length; row++)
        {
            yield return $"{layout.Snapshot.Tasks[row].Id} {layout.CanToggle(row)}";
        }

        for (var index = 0; index <= layout.Count; index++)
        {
            yield return $"{index}: {String.Join(", ", layout.LinksStartingIn(index, index).ToArray().Select(static x => x.Dependency))}";
            yield return $"{index}: {String.Join(", ", layout.LinksCrossing(index).Select(static x => x.Dependency.ToString()).Order(StringComparer.Ordinal))}";
        }
    }

    private static IEnumerable<string> Describe(RowLayout layout)
    {
        yield return $"{layout.Count} {layout.FilteredCount} {layout.TotalUnits} {layout.Uniform} {layout.LinkCount} {String.Join(" ", layout.TallRows())}";
        for (var index = 0; index < layout.Count; index++)
        {
            yield return $"{layout[index]} {layout.ResourceAt(index)} {layout.LevelAt(index)} {layout.IsParentAt(index)} {layout.Top(index)} {layout.UnitsAt(index)} {layout.IndexAtUnit(index)} {String.Join(" ", layout.LanesAt(index))}";
        }

        foreach (var id in layout.Snapshot.Tasks.Select(static x => x.Id))
        {
            yield return $"{id} {layout.AnchorOf(id)} {layout.IndexOf(id)} {layout.IsFiltered(id)} {layout.IsVisible(id)}";
        }
    }

    private static IEnumerable<string> Shown(RowLayout layout) =>
        Enumerable.Range(0, layout.Count).Select(x => $"{(layout[x] >= 0 ? layout.Snapshot.Tasks[layout[x]].Id : layout[x])} {(layout.ResourceAt(x) is >= 0 and var resource ? layout.Snapshot.Resources[resource].Id : null)}");

    private static IEnumerable<string> ColorsOf(GanttSnapshot snapshot, ColorOptions options)
    {
        var colors = snapshot.GetColors(options.Mode, options.AutoLevel, options.PaletteSize);
        return snapshot.Tasks.Select(x => $"{x.Id} {colors[x.Id]}");
    }
}
