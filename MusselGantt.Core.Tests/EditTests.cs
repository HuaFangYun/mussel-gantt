namespace MusselGantt;

using MusselGantt.Internal;

using static MusselGantt.TestData;

public sealed class EditTests
{
    [Fact]
    public void APreviewShowsThePushWithoutWriting()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)), Task("b", Nov(4), Nov(5)));
        gantt.Connect(Link("a", "b"));
        var version = gantt.Snapshot.Version;

        var preview = gantt.Preview(editor => editor.SetDates("a", S(Nov(4)), F(Nov(5))));

        Assert.Equal(version, gantt.Snapshot.Version);
        Assert.Equal(S(Nov(6)), preview.After.Find("b")!.Start);
        Assert.Contains("b", preview.ToArgs(GanttChangeOrigin.User).UpdatedTasks);
    }

    [Fact]
    public void APreviewIsWrittenAsOneChangeOnlyWhileTheGanttIsTheSame()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)));
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);
        var preview = gantt.Preview(editor => editor.SetProgress("a", 50));
        var stale = gantt.Preview(editor => editor.SetProgress("a", 70));

        Assert.True(gantt.Apply(preview, null, GanttChangeOrigin.User));
        Assert.False(gantt.Apply(stale, null, GanttChangeOrigin.User));

        Assert.Equal(50, gantt.Find("a")!.Progress);
        Assert.Equal(GanttChangeOrigin.User, Assert.Single(changes).Origin);
        Assert.True(gantt.CanUndo);
    }

    [Fact]
    public void ApplyingInsideAnUpdateJoinsTheUpdate()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)));
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        using (gantt.BeginUpdate())
        {
            gantt.SetProgress("a", 10);
            Assert.True(gantt.Apply(gantt.Preview(editor => editor.SetDates("a", S(Nov(3)), F(Nov(4)))), null, GanttChangeOrigin.User));
        }

        Assert.Single(changes);
        Assert.Equal((S(Nov(3)), 10), (gantt.Find("a")!.Start, gantt.Find("a")!.Progress));
    }

    [Fact]
    public void CopiedTasksKeepTheirTreeDependenciesAndAssignments()
    {
        var gantt = Create(Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("b", Nov(4), Nov(5), "g"), Task("c", Nov(6), Nov(6)));
        gantt.Add(new GanttResource { Id = "r", Name = "R" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        gantt.Connect(Link("a", "b"));
        gantt.Connect(Link("b", "c"));

        var clip = TaskClipboard.Copy(gantt.Snapshot, ["a", "g", "missing"]);
        List<string>? added = null;
        gantt.Write(null, GanttChangeOrigin.User, editor => added = TaskClipboard.Paste(editor, clip, null, "c", gantt.NewTaskId));

        Assert.Equal(["g", "a", "b"], clip.Tasks.Select(static x => x.Id));
        Assert.Equal(["g"], clip.Roots);
        Assert.Single(clip.Dependencies);
        Assert.Equal(3, added!.Count);
        var top = gantt.Snapshot.TopLevel;
        Assert.Equal(["g", added[0], "c"], top.Select(static x => x.Id));
        var copies = gantt.Snapshot.GetChildren(added[0]);
        Assert.Equal(["a", "b"], copies.Select(static x => x.Name));
        Assert.Equal(["r"], copies[0].Assignments.Select(static x => x.ResourceId));
        Assert.NotNull(gantt.Snapshot.FindDependency(copies[0].Id, copies[1].Id));
        Assert.Empty(gantt.Snapshot.GetSuccessors(copies[1].Id));
    }

    [Fact]
    public void PastedAssignmentsDropResourcesThatAreGone()
    {
        var gantt = Create(Task("a", Nov(2), Nov(3)));
        gantt.Add(new GanttResource { Id = "r", Name = "R" });
        gantt.Replace(gantt.Find("a")! with { Assignments = [new("r")] });
        var clip = TaskClipboard.Copy(gantt.Snapshot, ["a"]);
        gantt.DeleteResources(["r"]);

        List<string>? added = null;
        gantt.Write(null, GanttChangeOrigin.User, editor => added = TaskClipboard.Paste(editor, clip, null, null, gantt.NewTaskId));

        Assert.Empty(gantt.Find(added![0])!.Assignments);
    }

    [Fact]
    public void SeveralTasksMoveTogetherWhenOnlyTheWholeMoveIsValid()
    {
        var gantt = Create(Task("p", Nov(2), Nov(2)), Task("p0", Nov(2), Nov(3), "p"), Task("q", Nov(2), Nov(2)), Task("q0", Nov(2), Nov(3), "q"), Task("r2", Nov(4), Nov(5), "q"), Task("r1", Nov(2), Nov(3)));
        gantt.Connect(Link("r1", "r2"));
        gantt.Connect(Link("q", "p"));

        Assert.Throws<GanttException>(() => gantt.Move("r1", "p"));
        var preview = gantt.Preview(editor => editor.MoveTasks(["r1", "r2"], "p", null));

        Assert.Equal(["p0", "r1", "r2"], preview.After.GetChildren("p").Select(static x => x.Id));
        Assert.Equal(["q0"], preview.After.GetChildren("q").Select(static x => x.Id));
        Assert.Equal(preview.After.Find("q0")!.Finish, preview.After.Find("q")!.Finish);
    }

    [Fact]
    public void AFailedMoveOfSeveralTasksPutsTheEarlierOnesBackWithoutPushing()
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(4)), Task("s", Nov(3), Nov(3)), Task("g", Nov(2), Nov(2)), Task("a", Nov(2), Nov(3), "g"), Task("u", Nov(2), Nov(3))], [Link("p", "s"), Link("s", "g")]);

        var preview = gantt.Preview(editor =>
        {
            Assert.Throws<GanttException>(() => editor.MoveTasks(["p", "s"], "g", null));
            Assert.Throws<GanttException>(() => editor.MoveTasks(["p", "g"], "a", null));
            editor.SetProgress("u", 50);
        });

        Assert.Equal(["u"], preview.ToArgs(GanttChangeOrigin.User).UpdatedTasks);
        Assert.Equal(["p", "s", "g", "u"], preview.After.TopLevel.Select(static x => x.Id));
        Assert.Equal(["a"], preview.After.GetChildren("g").Select(static x => x.Id));
    }

    [Theory]
    [InlineData("a", "p", "b", "q")]
    [InlineData("b", "q", "a", "p")]
    public void MovesUnderTwoGroupsThatMakeACycleOnlyTogetherAreRefused(string id, string parentId, string otherId, string otherParentId)
    {
        var gantt = Unscheduled([Task("p", Nov(2), Nov(2)), Task("q", Nov(3), Nov(3)), Task("a", Nov(2), Nov(2)), Task("b", Nov(3), Nov(3))], [Link("p", "q"), Link("b", "a")]);
        var editor = new SnapshotEditor(gantt.Snapshot, null);

        Assert.Throws<GanttException>(() => editor.MoveTasks([(id, parentId, null), (otherId, otherParentId, null)]));
        editor.MoveTasks([(id, parentId, null)]);

        Assert.Equal((parentId, null), (editor.Find(id)!.ParentId, editor.Find(otherId)!.ParentId));
    }

    [Theory]
    [InlineData("", 0, GanttLagUnit.WorkingDays)]
    [InlineData("3", 3, GanttLagUnit.WorkingDays)]
    [InlineData("+2d", 2, GanttLagUnit.WorkingDays)]
    [InlineData("-4ed", -4, GanttLagUnit.CalendarDays)]
    [InlineData(" 5 ed ", 5, GanttLagUnit.CalendarDays)]
    public void LagsAreReadLikeThePredecessorColumn(string text, int value, GanttLagUnit unit)
    {
        var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

        Assert.Null(TextFormats.ReadLag(text, language, out var lag));
        Assert.Equal(new GanttLag(value, unit), lag);
    }

    [Theory]
    [InlineData("two", GanttReasonKind.Unreadable)]
    [InlineData("3x", GanttReasonKind.Unreadable)]
    [InlineData("+", GanttReasonKind.Unreadable)]
    [InlineData("999999", GanttReasonKind.OutOfRange)]
    public void UnreadableLagsGiveAReason(string text, GanttReasonKind kind)
    {
        var language = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(kind, TextFormats.ReadLag(text, language, out _)!.Kind);
    }
}
