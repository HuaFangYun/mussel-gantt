namespace MusselGantt;

using static MusselGantt.TestData;

public sealed class HistoryTests
{
    [Fact]
    public void UndoAndRedoMoveThroughTheVersions()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        var first = gantt.Snapshot;
        gantt.SetProgress("a", 30);
        var second = gantt.Snapshot;
        var origins = new List<GanttChangeOrigin>();
        gantt.Changed += (_, e) => origins.Add(e.Origin);

        gantt.Undo();
        Assert.Equal(0, gantt.Find("a")!.Progress);
        Assert.Equal(second.Version + 1, gantt.Snapshot.Version);
        Assert.True(gantt.CanRedo);
        gantt.Redo();
        Assert.Equal(30, gantt.Find("a")!.Progress);
        Assert.Equal([GanttChangeOrigin.Undo, GanttChangeOrigin.Redo], origins);
        Assert.Equal(first.Version + 3, gantt.Snapshot.Version);
    }

    [Fact]
    public void PushedTasksComeBackInTheSameStep()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(4)), Task("c", Nov(5), Nov(5)));
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));
        gantt.ClearHistory();

        gantt.SetFinish("a", F(Nov(9)));
        Assert.Equal((Nov(11), Nov(11)), DatesOf(gantt, "c"));
        var targets = gantt.UndoStep();

        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "b"));
        Assert.Equal((Nov(5), Nov(5)), DatesOf(gantt, "c"));
        Assert.Equal(["a"], targets);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void MergedChangesJoinThePreviousStep()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));

        gantt.SetProgress("a", 10);
        gantt.Replace(gantt.Find("a")! with { Name = "Merged" }, new GanttWriteOptions { History = GanttHistoryMode.Merge });
        gantt.Undo();

        Assert.Equal((0, "a"), (gantt.Find("a")!.Progress, gantt.Find("a")!.Name));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void MergeWithoutAStepRecords()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));

        gantt.SetProgress("a", 10, new GanttWriteOptions { History = GanttHistoryMode.Merge });

        Assert.True(gantt.CanUndo);
    }

    [Fact]
    public void SkippedChangesStayThroughUndo()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.Add(Task("b", Nov(3), Nov(3)));
        gantt.SetProgress("a", 20);

        gantt.Replace(gantt.Find("b")! with { Name = "From server" }, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();
        Assert.Equal("From server", gantt.Find("b")!.Name);
        Assert.Equal(0, gantt.Find("a")!.Progress);
        gantt.Undo();
        Assert.Null(gantt.Find("b"));
        gantt.Redo();

        Assert.Equal("From server", gantt.Find("b")!.Name);
    }

    [Fact]
    public void SkippedDeletesRemoveTheTaskFromEveryVersion()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));
        gantt.Connect(Link("a", "b"));
        gantt.SetProgress("b", 10);

        gantt.Delete(["b"], new GanttWriteOptions { History = GanttHistoryMode.Skip });

        Assert.False(gantt.CanUndo);
        Assert.Empty(gantt.Snapshot.Dependencies);
    }

    [Fact]
    public void SkippedChangesDoNotPushInOlderVersions()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("c", Nov(4), Nov(4)));
        gantt.Connect(Link("a", "c"));
        gantt.Disconnect("a", "c");

        gantt.SetFinish("a", F(Nov(9)), new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.Undo();

        Assert.Equal((Nov(2), Nov(9)), DatesOf(gantt, "a"));
        Assert.Equal((Nov(4), Nov(4)), DatesOf(gantt, "c"));
        Assert.Equal("c", Assert.Single(gantt.Snapshot.Violations).TaskId);
    }

    [Fact]
    public void StepsBeyondTheLimitAreDropped()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.UndoLimit = 2;

        gantt.SetProgress("a", 10);
        gantt.SetProgress("a", 20);
        gantt.SetProgress("a", 30);
        gantt.Undo();
        gantt.Undo();

        Assert.False(gantt.CanUndo);
        Assert.Equal(10, gantt.Find("a")!.Progress);
    }

    [Fact]
    public void NewStepsDropRedo()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.SetProgress("a", 10);
        gantt.Undo();

        gantt.SetProgress("a", 20);

        Assert.False(gantt.CanRedo);
    }

    [Fact]
    public void AWriteThatChangesNothingIsNotAChange()
    {
        var gantt = Create(Task("a", Nov(2), Nov(4)));
        gantt.Replace(gantt.Find("a")! with { Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))) });
        gantt.SetProgress("a", 10);
        gantt.Undo();
        var version = gantt.Snapshot.Version;
        var changed = 0;
        gantt.Changed += (_, _) => changed++;

        gantt.SetStart("a", S(Nov(3)));

        Assert.Equal((Nov(9), Nov(11)), DatesOf(gantt, "a"));
        Assert.Equal((version, 0), (gantt.Snapshot.Version, changed));
        Assert.True(gantt.CanRedo);
        gantt.Undo();
        Assert.Equal((Nov(2), Nov(4)), DatesOf(gantt, "a"));
    }

    [Fact]
    public void ModifiedFollowsTheSavedContent()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.MarkSaved();

        gantt.SetProgress("a", 10);
        Assert.True(gantt.IsModified);
        gantt.Undo();
        Assert.False(gantt.IsModified);
        gantt.SetProgress("a", 20, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        Assert.True(gantt.IsModified);
        gantt.MarkSaved();
        Assert.False(gantt.IsModified);
    }

    [Fact]
    public void ClearingTheHistoryForgetsEverything()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)));
        gantt.SetProgress("a", 10);
        gantt.Undo();

        gantt.ClearHistory();

        Assert.False(gantt.CanUndo);
        Assert.False(gantt.CanRedo);
    }
}
