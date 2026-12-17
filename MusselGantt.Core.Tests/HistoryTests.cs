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
    public void AStepWhoseDatesNoLongerFitIsDropped()
    {
        var gantt = Create(Task("a", Nov(9), Nov(10)));
        gantt.SetDates("a", S(Nov(2)), F(Nov(3)));

        gantt.SetFinish("a", F(Nov(4)), new GanttWriteOptions { History = GanttHistoryMode.Skip });

        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void AMilestoneStepThatNoLongerFitsIsDropped()
    {
        var gantt = Create(Milestone("a", Nov(9)));
        gantt.Replace(gantt.Find("a")! with { Kind = GanttTaskKind.Task, Start = S(Nov(9)) });

        gantt.SetFinish("a", F(Nov(10)), new GanttWriteOptions { History = GanttHistoryMode.Skip });

        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void AGroupThatIsATaskAgainTakesItsOwnDatesAndProgressBack()
    {
        var gantt = Create(Task("g", Nov(2), Nov(3)) with { Progress = 40 }, Task("a", Nov(4), Nov(4)));
        gantt.Move("a", "g");
        gantt.SetFinish("a", F(Nov(6)), new GanttWriteOptions { History = GanttHistoryMode.Skip });
        gantt.SetProgress("a", 10, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        Assert.Equal((S(Nov(4)), F(Nov(6)), 10), Values("g"));

        gantt.Undo();
        Assert.Equal((S(Nov(2)), F(Nov(3)), 40), Values("g"));
        Assert.Equal((S(Nov(4)), F(Nov(6)), 10), Values("a"));

        (DateTime Start, DateTime Finish, int Progress) Values(string id) => (gantt.Find(id)!.Start, gantt.Find(id)!.Finish, gantt.Find(id)!.Progress);
    }

    [Fact]
    public void AMoveThatCannotBeTakenBackLeavesTheOthersOfItsStepFree()
    {
        var gantt = Create(Task("p", Nov(2), Nov(2)), Task("a", Nov(2), Nov(2), "p"), Task("q", Nov(2), Nov(2)), Task("b", Nov(2), Nov(2), "q"), Task("r", Nov(2), Nov(2)));
        using (gantt.BeginUpdate())
        {
            gantt.Move("a", "r");
            gantt.Move("b", "r");
        }

        gantt.Delete(["p"], new GanttWriteOptions { History = GanttHistoryMode.Skip });

        gantt.Undo();
        Assert.Equal(("r", "q"), (gantt.Find("a")!.ParentId, gantt.Find("b")!.ParentId));
        gantt.Redo();
        Assert.Equal(("r", "r"), (gantt.Find("a")!.ParentId, gantt.Find("b")!.ParentId));
    }

    [Fact]
    public void AMergeThatTakesItsStepBackLeavesNoStepWithoutEffectBelowIt()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3)));
        gantt.SetProgress("a", 10);
        gantt.SetProgress("b", 10);
        gantt.SetProgress("a", 0, new GanttWriteOptions { History = GanttHistoryMode.Skip });
        Assert.True(gantt.CanUndo);

        gantt.SetProgress("b", 0, new GanttWriteOptions { History = GanttHistoryMode.Merge });

        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void ADeletedTaskAndAMovedSiblingOfOneStepReturnToTheirPlaces()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("b", Nov(2), Nov(2)), Task("c", Nov(2), Nov(2)), Task("d", Nov(2), Nov(2)));

        using (gantt.BeginUpdate())
        {
            gantt.Delete(["a"]);
            gantt.Move("b", null);
        }

        Assert.Equal(["c", "d", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        gantt.Undo();
        Assert.Equal(["a", "b", "c", "d"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        gantt.Redo();
        Assert.Equal(["c", "d", "b"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void UndoneDeletesBringBackTheSameObjectsInTheSamePlaces()
    {
        var gantt = Create(Task("a", Nov(2), Nov(2)), Task("g", Nov(3), Nov(4)), Task("b", Nov(3), Nov(3), "g"), Task("c", Nov(4), Nov(4), "g"), Task("d", Nov(5), Nov(5)));
        gantt.Add(new GanttResource { Id = "r" });
        gantt.Add(new GanttResource { Id = "s" });
        gantt.Replace(gantt.Find("b")! with { Assignments = [new("r")] });
        gantt.Connect(Link("a", "g"));
        gantt.Connect(Link("b", "c"));
        gantt.Connect(Link("a", "d"));
        var before = gantt.Snapshot;

        using (gantt.BeginUpdate())
        {
            gantt.Delete(["g"]);
            gantt.DeleteResources(["r"]);
        }

        gantt.Undo();

        Assert.Equal(before.Tasks, gantt.Snapshot.Tasks, ReferenceEqualityComparer.Instance);
        Assert.Equal(before.Dependencies, gantt.Snapshot.Dependencies, ReferenceEqualityComparer.Instance);
        Assert.Equal(before.Resources, gantt.Snapshot.Resources, ReferenceEqualityComparer.Instance);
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
