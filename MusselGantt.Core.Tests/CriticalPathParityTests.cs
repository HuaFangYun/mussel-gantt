namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class CriticalPathParityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACarriedCriticalPathMatchesOneFoundAgain(bool multiple)
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var random = new RandomEdits(seed);
            var gantt = random.CreateGantt();
            var options = new CriticalOptions(seed % 3, multiple);
            var carried = new CriticalIndex(options);
            for (var step = 0; step < 60; step++)
            {
                carried.MoveTo(gantt.Snapshot);
                var found = new CriticalIndex(options);
                found.MoveTo(gantt.Snapshot);
                Assert.True(Describe(found, gantt.Snapshot).SequenceEqual(Describe(carried, gantt.Snapshot), StringComparer.Ordinal), $"seed {seed}, step {step}");
                switch (random.Next(12))
                {
                    case 0:
                        gantt.Undo();
                        break;
                    case 1:
                        gantt.Redo();
                        break;
                    default:
                        RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, random.Create(gantt.Snapshot).Run));
                        break;
                }
            }
        }
    }

    [Fact]
    public void ChangesOfAGroupReachTheTasksInside()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)),
            Task("a", Nov(2), Nov(3), "g"),
            Task("b", Nov(4), Nov(5), "g"),
            Task("c", Nov(5), Nov(10)),
            Task("z", Nov(2), Nov(13)));
        gantt.Connect(Link("g", "c", GanttDependencyType.StartToStart));
        var carried = Follow(gantt, 0);

        Assert.Equal(6, SlackOf(carried, gantt, "b"));
        gantt.Shift("a", 2);
        Assert.Equal(4, SlackOf(carried, gantt, "b"));
        gantt.Replace(gantt.Find("g")! with { Deadline = F(Nov(6)) });
        Assert.Equal(1, SlackOf(carried, gantt, "b"));
    }

    [Fact]
    public void AMovedGroupLeavesTheLimitsOfItsOldParent()
    {
        var gantt = Create(
            Task("g", Nov(2), Nov(2)) with { Deadline = F(Nov(6)) },
            Task("h", Nov(2), Nov(2), "g"),
            Task("a", Nov(2), Nov(3), "h"),
            Task("z", Nov(2), Nov(13)));
        var carried = Follow(gantt, 0);

        Assert.Equal(3, SlackOf(carried, gantt, "a"));
        gantt.Move("h", null);
        Assert.Equal(8, SlackOf(carried, gantt, "a"));
    }

    [Fact]
    public void ALineFollowsTheTaskAtItsStart()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)));
        gantt.Connect(Link("a", "b"));
        var carried = Follow(gantt, 1);

        Assert.True(IsCritical(carried, gantt));
        gantt.SetFinish("a", F(Nov(2)));
        Assert.Equal(1, SlackOf(carried, gantt, "a"));
        Assert.False(IsCritical(carried, gantt));
    }

    private static CriticalIndex Follow(Gantt gantt, int slackLimit)
    {
        var index = new CriticalIndex(new CriticalOptions(slackLimit, false));
        index.MoveTo(gantt.Snapshot);
        return index;
    }

    private static double? SlackOf(CriticalIndex index, Gantt gantt, string id)
    {
        index.MoveTo(gantt.Snapshot);
        return index.StateOf(gantt.Snapshot.Index.Tasks.SlotOf(id)).Slack;
    }

    private static bool IsCritical(CriticalIndex index, Gantt gantt)
    {
        index.MoveTo(gantt.Snapshot);
        return index.IsCritical(gantt.Snapshot.Index.Links.Links[0]);
    }

    private static IEnumerable<string> Describe(CriticalIndex index, GanttSnapshot snapshot) =>
    [
        .. snapshot.Index.Rows.Slots.ToArray().Select(x => $"{snapshot.Index.Tasks[x].Task.Id} {index.StateOf(x)} {index.LateFinishOf(x):O}"),
        .. snapshot.Index.Links.Links.Where(static x => (x.From >= 0) && (x.To >= 0)).Select(x => $"{x.Dependency.Key} {index.IsCritical(x)}")
    ];
}
