namespace MusselGantt;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

using static MusselGantt.TestData;

public sealed class BindingIntakeTests
{
    [Fact]
    public void AChangedPropertyIsTakenWithoutHistoryAndThePushIsWrittenToTheOtherItems()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))], Steps = [new Step { From = 1, To = 2 }] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        gantt.Shift("2", 1);
        var changes = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => changes.Add(e);

        project.Jobs[0].End = F(Nov(5));

        Assert.Equal(F(Nov(5)), gantt.Find("1")!.Finish);
        Assert.Equal((S(Nov(6)), F(Nov(9))), (project.Jobs[1].Begin, project.Jobs[1].End));
        Assert.Equal(GanttChangeOrigin.Api, Assert.Single(changes).Origin);
        gantt.Undo();
        Assert.Equal(F(Nov(5)), gantt.Find("1")!.Finish);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void APropertyThatIsNotBoundIsIgnored()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var changed = 0;
        gantt.Changed += (_, _) => changed++;
        Assert.Throws<GanttException>(() => project.Jobs[0].Begin = S(Nov(5)));

        project.Jobs[0].Memo = "x";

        Assert.Equal(0, changed);
    }

    [Fact]
    public void AValueThatDoesNotFitThrowsLikeTheApiAndALaterChangeIsTaken()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        Assert.Throws<GanttException>(() => project.Jobs[0].Begin = S(Nov(5)));
        Assert.Equal(S(Nov(2)), gantt.Find("1")!.Start);
        project.Jobs[1].Title = "z";
        Assert.Equal("z", gantt.Find("2")!.Name);
        project.Jobs[0].End = F(Nov(6));

        Assert.Equal((S(Nov(5)), F(Nov(6))), (gantt.Find("1")!.Start, gantt.Find("1")!.Finish));
    }

    [Fact]
    public void AnItemThatCouldNotBeTakenIsTakenWithTheNextChangeOfTheList()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var item = Item(2, "b", Nov(5), Nov(4));
        Assert.Throws<GanttException>(() => project.Jobs.Add(item));
        item.End = F(Nov(6));
        Assert.False(gantt.Snapshot.Contains("2"));

        project.Jobs.Add(Item(3, "c", Nov(4), Nov(4)));

        Assert.Equal(["1", "2", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void AnItemThatIsInTheListTwiceIsRefusedUntilOneOfThemLeaves()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        Assert.Throws<GanttException>(() => project.Jobs.Add(project.Jobs[0]));
        Assert.Equal(["1", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        project.Jobs.RemoveAt(0);
        Assert.Equal(["2", "1"], gantt.Snapshot.Tasks.Select(static x => x.Id));

        var item = Item(3, "c", Nov(6), Nov(6));
        var scope = gantt.BeginUpdate();
        project.Jobs.Add(item);
        project.Jobs.Add(item);
        Assert.Throws<GanttException>(scope.Dispose);
        project.Jobs.RemoveAt(3);
        Assert.Equal(["2", "1", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ChangesOfOtherItemsAreTakenWhileAnItemIsInTheListTwice()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        Assert.Throws<GanttException>(() => project.Jobs.Add(project.Jobs[0]));

        project.Jobs[1].Title = "z";

        Assert.Equal("z", gantt.Find("2")!.Name);
    }

    [Fact]
    public void ARenameThatFailsIsNotTriedAgainByTheNextChange()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        Assert.Throws<GanttException>(() => project.Jobs[0].Id = 2);
        project.Jobs[1].Title = "z";

        Assert.Equal(["1", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal("z", gantt.Find("2")!.Name);
    }

    [Fact]
    public void ChangesInsideBeginUpdateAreTakenTogetherWhenTheScopeCloses()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var changed = 0;
        gantt.Changed += (_, _) => changed++;

        using (gantt.BeginUpdate())
        {
            project.Jobs[0].Begin = S(Nov(5));
            project.Jobs[0].End = F(Nov(6));
            Assert.Equal((0, S(Nov(2))), (changed, gantt.Find("1")!.Start));
        }

        Assert.Equal(1, changed);
        Assert.Equal((S(Nov(5)), F(Nov(6))), (gantt.Find("1")!.Start, gantt.Find("1")!.Finish));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void AnItemWaitingInsideAnUpdateIsNotOverwrittenByTheWritesOfTheScope()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))], Steps = [new Step { From = 1, To = 2 }] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var seen = new List<(string Title, DateTime Begin)>();
        gantt.Changed += (_, _) => seen.Add((project.Jobs[1].Title, project.Jobs[1].Begin));

        using (gantt.BeginUpdate())
        {
            project.Jobs[1].Title = "renamed";
            gantt.SetFinish("1", F(Nov(4)));
        }

        Assert.Equal(("renamed", S(Nov(4))), seen[0]);
        Assert.Equal("renamed", gantt.Find("2")!.Name);
        Assert.Equal(gantt.Find("2")!.Start, project.Jobs[1].Begin);
    }

    [Fact]
    public void AnAssignmentItemWaitingInsideAnUpdateIsNotOverwrittenByTheWritesOfTheScope()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))], Members = [new Member { Id = 1, Name = "A" }], Duties = [new Duty { JobId = 1, MemberId = 1 }] };
        var gantt = new Gantt();
        BindAll(gantt, project, units: true);
        var task = gantt.Find("1")!;

        using (gantt.BeginUpdate())
        {
            project.Duties[0].Units = 50;
            gantt.Replace(task with { Assignments = [new GanttAssignment("1", 80)] });
        }

        Assert.Equal((50, 50), (gantt.Find("1")!.Assignments[0].Units, project.Duties[0].Units));
    }

    [Fact]
    public void AnItemAddedToTheListBecomesATaskInItsPlace()
    {
        var project = new Project { Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "k", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        project.Jobs.Insert(2, Item(5, "n", Nov(4), Nov(4), 1));
        project.Jobs.Insert(1, Item(6, "m", Nov(2), Nov(2), 1));

        Assert.Equal(["1", "6", "2", "5", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([1, 6, 2, 5, 3], project.Jobs.Select(static x => x.Id));
        Assert.Equal(F(Nov(4)), project.Jobs[0].End);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void ItemsCanMoveUnderAGroupAddedInTheSameUpdate()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs.Insert(0, Item(10, "g", Nov(9), Nov(2)));
            project.Jobs[1].ParentId = 10;
            project.Jobs.Insert(2, Item(11, "c", Nov(6), Nov(6), 10));
        }

        Assert.Equal(["10", "1", "11", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal((S(Nov(2)), F(Nov(6))), (project.Jobs[0].Begin, project.Jobs[0].End));
    }

    [Fact]
    public void ANewItemWithoutAnIdGetsOne()
    {
        var board = new Board { Cards = [new Card { Key = "a", Begin = Nov(2), End = Nov(3) }] };
        var gantt = new Gantt();
        gantt.Bind(board, static b => b.Tasks(static x => x.Cards, static t => t.Id(static x => x.Key).Start(static x => x.Begin).Finish(static x => x.End)));

        board.Cards.Add(new Card { Begin = Nov(4), End = Nov(4) });

        Assert.Equal(16, board.Cards[1].Key!.Length);
        Assert.Equal(board.Cards[1].Key, gantt.Snapshot.Tasks[1].Id);
    }

    [Fact]
    public void RemovingAGroupRemovesItsSubtasksFromTheList()
    {
        var project = new Project
        {
            Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "b", Nov(2), Nov(2), 1), Item(4, "k", Nov(4), Nov(5))],
            Steps = [new Step { From = 2, To = 4 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);

        project.Jobs.RemoveAt(0);

        Assert.Equal(["4"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([4], project.Jobs.Select(static x => x.Id));
        Assert.Empty(project.Steps);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void SubtasksMovedOutOfAGroupThatIsRemovedInTheSameUpdateStay(int? parentId)
    {
        var project = new Project { Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "b", Nov(2), Nov(2), 2), Item(4, "k", Nov(4), Nov(5)), Item(5, "c", Nov(2), Nov(2), 1)] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs[1].ParentId = parentId;
            project.Jobs.RemoveAt(0);
        }

        Assert.Equal(["2", "3", "4"], gantt.Snapshot.Tasks.Select(static x => x.Id).Order());
        Assert.Equal((parentId?.ToString(CultureInfo.InvariantCulture), "2"), (gantt.Find("2")!.ParentId, gantt.Find("3")!.ParentId));
        Assert.Equal([2, 3, 4], project.Jobs.Select(static x => x.Id).Order());
    }

    [Fact]
    public void AnItemWithTheIdOfARemovedSubtaskIsANewTaskWhereItWasAdded()
    {
        var project = new Project { Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "k", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs.RemoveAt(1);
            project.Jobs.RemoveAt(0);
            project.Jobs.Add(Item(2, "n", Nov(6), Nov(6)));
        }

        Assert.Equal([("3", null), ("2", null)], gantt.Snapshot.Tasks.Select(static x => (x.Id, x.ParentId)));
        Assert.Equal([3, 2], project.Jobs.Select(static x => x.Id));
        project.Jobs[1].Title = "m";
        Assert.Equal("m", gantt.Find("2")!.Name);
    }

    [Fact]
    public void ANewItemWithTheIdOfASubtaskThatStaysInTheListIsRefused()
    {
        var project = new Project { Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "k", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        var scope = gantt.BeginUpdate();
        project.Jobs[1].ParentId = null;
        project.Jobs.RemoveAt(0);
        project.Jobs.Add(Item(2, "n", Nov(6), Nov(6)));

        Assert.Throws<GanttException>(scope.Dispose);
        Assert.Equal([("1", null), ("2", "1"), ("3", null)], gantt.Snapshot.Tasks.Select(static x => (x.Id, x.ParentId)));
    }

    [Fact]
    public void AnItemRemovedWhileTheGanttMovesItsSiblingLeavesTheList()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(4), Nov(4))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs.RemoveAt(1);
            gantt.MoveUp("3");
        }

        Assert.Equal(["1", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([1, 3], project.Jobs.Select(static x => x.Id));
    }

    [Fact]
    public void MovingAnItemInTheListMovesOnlyItsTask()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(4), Nov(4)), Item(4, "d", Nov(4), Nov(4))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        GanttChangedEventArgs? last = null;
        gantt.Changed += (_, e) => last = e;

        project.Jobs.Move(3, 0);

        Assert.Equal(["4", "1", "2", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(["4"], last!.UpdatedTasks);
        project.Jobs.Move(0, 2);

        Assert.Equal(["1", "2", "4", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([1, 2, 4, 3], project.Jobs.Select(static x => x.Id));
        Assert.Equal(["4"], last.UpdatedTasks);
    }

    [Fact]
    public void ATaskAddedNextToAnItemThatMovesInTheSameUpdateFollowsTheItem()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(6), Nov(6))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs.Move(0, 2);
            gantt.Add(Task("4", Nov(9), Nov(9)), "2");
        }

        Assert.Equal([2, 3, 1, 4], project.Jobs.Select(static x => x.Id));
        Assert.Equal(["2", "3", "1", "4"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void AnItemTheAppAddsWhileTheGanttWritesIsTakenWithTheNextChangeOfTheList()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        project.Jobs[0].PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Job.Title))
            {
                project.Jobs.Insert(0, Item(3, "c", Nov(6), Nov(6)));
            }
        };

        gantt.Replace(gantt.Find("1")! with { Name = "x" });
        project.Jobs.Add(Item(4, "d", Nov(9), Nov(9)));

        Assert.Equal(["3", "1", "2", "4"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([3, 1, 2, 4], project.Jobs.Select(static x => x.Id));
    }

    [Fact]
    public void AChangedNumberMovesTheTaskAndTheNumbersAreWrittenAgain()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3), order: 0), Item(2, "b", Nov(4), Nov(5), order: 1), Item(3, "c", Nov(4), Nov(4), order: 2)] };
        var gantt = new Gantt();
        BindAll(gantt, project, order: true);

        project.Jobs[0].Order = 5;

        Assert.Equal(["2", "3", "1"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([2, 0, 1], project.Jobs.Select(static x => x.Order));
    }

    [Fact]
    public void ChangingAnIdRenamesTheTaskAndTheItemsThatPointToIt()
    {
        var project = new Project
        {
            Jobs = [Item(-1, "g", Nov(2), Nov(3)), Item(-2, "a", Nov(2), Nov(3), -1), Item(3, "k", Nov(4), Nov(5))],
            Steps = [new Step { From = -2, To = 3 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);
        gantt.Shift("3", 1);

        project.Jobs[0].Id = 101;
        project.Jobs[1].Id = 102;

        Assert.Equal(["101", "102", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal((101, 102), (project.Jobs[1].ParentId, project.Steps[0].From));
        gantt.Undo();
        Assert.Equal(S(Nov(4)), gantt.Find("3")!.Start);
        Assert.Equal("102", gantt.Snapshot.Dependencies[0].PredecessorId);
    }

    [Fact]
    public void ReplacingTheListReadsItAgainAndClearsTheHistory()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        gantt.Shift("1", 1);

        project.Jobs = [Item(7, "z", Nov(9), Nov(10))];
        Assert.Equal(["7"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        project.Jobs.Add(Item(8, "y", Nov(11), Nov(11)));

        Assert.Equal(["7", "8"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void ClearingTheListReadsItAgainAndClearsTheHistory()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        gantt.Shift("1", 1);
        GanttChangedEventArgs? last = null;
        gantt.Changed += (_, e) => last = e;

        project.Jobs.Clear();

        Assert.Empty(gantt.Snapshot.Tasks);
        Assert.True(last!.IsReset);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void RefreshTakesTheChangesOfPlainObjectsWithoutHistory()
    {
        var plan = new PlainPlan { Tasks = [Plain(1, Nov(2), Nov(3)), Plain(2, Nov(4), Nov(5)), Plain(3, Nov(4), Nov(4))] };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End)));
        gantt.Shift("3", 1);
        plan.Tasks[0].End = Nov(4);
        plan.Tasks[0].Id = 11;
        plan.Tasks.RemoveAt(1);
        plan.Tasks.Add(Plain(9, Nov(6), Nov(6)));

        Assert.Equal(["1", "2", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        binding.Refresh();

        Assert.Equal(["11", "3", "9"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(F(Nov(4)), gantt.Find("11")!.Finish);
        gantt.Undo();
        Assert.Equal(S(Nov(4)), gantt.Find("3")!.Start);
        Assert.Equal(["11", "3", "9"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void APlainAssignmentItemIsReadAgainOnlyByRefresh()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))], Members = [new Member { Id = 1, Name = "A" }], PlainDuties = [new PlainDuty { JobId = 1, MemberId = 1 }] };
        var gantt = new Gantt();
        var binding = gantt.Bind(project, static b => b
            .Resources(static x => x.Members, static r => r.Id(static x => x.Id).Name(static x => x.Name))
            .Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End))
            .Assignments(static x => x.PlainDuties, static a => a.Task(static x => x.JobId).Resource(static x => x.MemberId).Units(static x => x.Units)));

        project.PlainDuties[0].Units = 50;
        project.PlainDuties.Add(new PlainDuty { JobId = 2, MemberId = 1 });

        Assert.Equal(100, gantt.Find("1")!.Assignments[0].Units);
        binding.Refresh();
        Assert.Equal(50, gantt.Find("1")!.Assignments[0].Units);
    }

    [Fact]
    public void ADateOnItsOwnDayKeepsTheTimeWhenTheItemIsReadAgain()
    {
        var plan = new PlainPlan
        {
            Tasks =
            [
                new PlainTask { Id = 1, Name = "g", Begin = Nov(2), End = Nov(3) },
                new PlainTask { Id = 2, Name = "a", Begin = Nov(2), End = Nov(3), Parent = 1 }
            ]
        };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Name).Start(static x => x.Begin).Finish(static x => x.End).Deadline(static x => x.Due).Parent(static x => x.Parent)));
        gantt.SetDuration("2", 1.5);
        gantt.Replace(gantt.Find("2")! with { Deadline = At(Nov(6), 12) });
        plan.Tasks[0].Name = "g2";
        plan.Tasks[1].Name = "a2";

        binding.Refresh();

        Assert.Equal(("g2", "a2"), (gantt.Find("1")!.Name, gantt.Find("2")!.Name));
        Assert.Equal((At(Nov(3), 12), At(Nov(3), 12), At(Nov(6), 12)), (gantt.Find("1")!.Finish, gantt.Find("2")!.Finish, gantt.Find("2")!.Deadline));
        plan.Tasks[1].End = Nov(4);
        plan.Tasks[1].Due = Nov(9);
        binding.Refresh();
        Assert.Equal((F(Nov(4)), F(Nov(9))), (gantt.Find("2")!.Finish, gantt.Find("2")!.Deadline));
    }

    [Fact]
    public void RefreshWithAReplacedListReadsItAgain()
    {
        var plan = new PlainPlan { Tasks = [Plain(1, Nov(2), Nov(3))] };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End)));
        gantt.Shift("1", 1);
        plan.Tasks = [Plain(5, Nov(9), Nov(9))];

        binding.Refresh();

        Assert.Equal(["5"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void TheWritesOfTheGanttAreNotTakenBack()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var changed = 0;
        gantt.Changed += (_, _) => changed++;

        gantt.SetDates("1", S(Nov(4)), F(Nov(5)));
        gantt.Undo();

        Assert.Equal(2, changed);
        Assert.False(gantt.CanUndo);
        Assert.Equal(S(Nov(2)), project.Jobs[0].Begin);
    }

    [Fact]
    public void DependenciesFollowTheirList()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(4), Nov(4))] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        project.Steps.Add(new Step { From = 1, To = 3 });
        Assert.Equal(("1", "3"), (gantt.Snapshot.Dependencies[0].PredecessorId, gantt.Snapshot.Dependencies[0].SuccessorId));
        project.Steps[0].Lag = 2;
        Assert.True(gantt.Find("3")!.Start > S(Nov(4)));
        Assert.Equal(gantt.Find("3")!.Start, project.Jobs[2].Begin);
        project.Steps[0].From = 2;
        Assert.Equal(("2", 2), (gantt.Snapshot.Dependencies[0].PredecessorId, gantt.Snapshot.Dependencies[0].Lag.Value));
        Assert.Single(project.Steps);
        project.Steps.RemoveAt(0);

        Assert.Empty(gantt.Snapshot.Dependencies);
        Assert.False(gantt.CanUndo);
    }

    [Fact]
    public void ResourcesAndAssignmentsFollowTheirLists()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 1, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);

        project.Members.Add(new Member { Id = 2, Name = "B" });
        project.Duties.Add(new Duty { JobId = 1, MemberId = 2 });
        Assert.Equal(["1", "2"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        project.Members[0].Name = "Ann";
        project.Members[1].Id = 20;
        Assert.Equal(("Ann", 20), (gantt.Snapshot.Resources[0].Name, project.Duties[1].MemberId));
        Assert.Equal(["1", "20"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        project.Duties[0].JobId = 2;
        Assert.Equal(["20"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal(["1"], gantt.Find("2")!.Assignments.Select(static x => x.ResourceId));
        project.Members.RemoveAt(0);
        project.Members.Insert(0, new Member { Id = 3, Name = "C" });

        Assert.Equal(["3", "20"], gantt.Snapshot.Resources.Select(static x => x.Id));
        Assert.Empty(gantt.Find("2")!.Assignments);
        Assert.Single(project.Duties);
    }

    [Fact]
    public void DependenciesThatExchangeTheirEndsAreFollowed()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(2), Nov(3)), Item(4, "d", Nov(4), Nov(5))],
            Steps = [new Step { From = 1, To = 2 }, new Step { From = 3, To = 4 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            (project.Steps[0].From, project.Steps[0].To, project.Steps[1].From, project.Steps[1].To) = (3, 4, 1, 2);
        }

        project.Steps[0].Lag = 1;
        project.Steps[1].Lag = 2;

        Assert.Equal((2, 1), (gantt.Snapshot.FindDependency("1", "2")!.Lag.Value, gantt.Snapshot.FindDependency("3", "4")!.Lag.Value));
        Assert.Equal([(3, 4, 1), (1, 2, 2)], project.Steps.Select(static x => (x.From, x.To, x.Lag)));
    }

    [Fact]
    public void ATaskHandedOverWhileItsResourceIsRemovedKeepsTheNewAssignment()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3))],
            Members = [new Member { Id = 1, Name = "A" }, new Member { Id = 2, Name = "B" }],
            Duties = [new Duty { JobId = 1, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Members.RemoveAt(0);
            project.Duties.Add(new Duty { JobId = 1, MemberId = 2 });
        }

        Assert.Equal(["2"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal((1, 2), (Assert.Single(project.Duties).JobId, project.Duties[0].MemberId));
    }

    [Fact]
    public void AnItemThatTakesTheIdOfARemovedItemInTheSameIntakeIsFollowed()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))],
            Steps = [new Step { From = 1, To = 2 }],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 1, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var job = Item(1, "a2", Nov(2), Nov(3));
        var step = new Step { From = 1, To = 2 };
        var member = new Member { Id = 1, Name = "A2" };
        var duty = new Duty { JobId = 1, MemberId = 1 };

        using (gantt.BeginUpdate())
        {
            project.Jobs[0] = job;
            project.Steps[0] = step;
            project.Members[0] = member;
            project.Duties[0] = duty;
        }

        gantt.Replace(gantt.Find("1")! with { Name = "a3" });
        gantt.Replace(gantt.Snapshot.FindResource("1")! with { Name = "A3" });
        gantt.Replace(Link("1", "2", lag: 1));
        gantt.Replace(gantt.Find("1")! with { Assignments = [] });

        Assert.Equal(("a3", "A3", 1), (job.Title, member.Name, step.Lag));
        Assert.Empty(project.Duties);
        job.Title = "a4";
        member.Name = "A4";
        Assert.Equal(("a4", "A4"), (gantt.Find("1")!.Name, gantt.Snapshot.FindResource("1")!.Name));
    }

    [Fact]
    public void ATaskItemReplacedWithAnotherItemWithTheSameIdKeepsItsSubtasksDependenciesAndAssignments()
    {
        var project = new Project
        {
            Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "b", Nov(4), Nov(5))],
            Steps = [new Step { From = 2, To = 3 }],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 3, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var group = Item(1, "g2", Nov(2), Nov(3));
        var job = Item(3, "b2", Nov(4), Nov(6));

        project.Jobs[2] = job;
        Assert.Equal((1, 1, 1, 1), (gantt.Snapshot.Dependencies.Length, gantt.Find("3")!.Assignments.Length, project.Steps.Count, project.Duties.Count));
        project.Jobs[0] = group;

        Assert.Equal(["1", "2", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(("g2", "1", "b2", F(Nov(6))), (gantt.Find("1")!.Name, gantt.Find("2")!.ParentId, gantt.Find("3")!.Name, gantt.Find("3")!.Finish));
        Assert.Equal(("2", "3"), (gantt.Snapshot.Dependencies.Single().PredecessorId, gantt.Snapshot.Dependencies.Single().SuccessorId));
        Assert.Equal(["1"], gantt.Find("3")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal([1, 2, 3], project.Jobs.Select(static x => x.Id));
        Assert.Equal((1, 1), (project.Steps.Count, project.Duties.Count));
        job.Title = "b3";
        group.Title = "g3";
        Assert.Equal(("g3", "b3"), (gantt.Find("1")!.Name, gantt.Find("3")!.Name));
    }

    [Fact]
    public void AResourceItemReplacedWithAnotherItemWithTheSameIdKeepsItsAssignments()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3))],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 1, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var member = new Member { Id = 1, Name = "A2" };

        project.Members[0] = member;

        Assert.Equal("A2", gantt.Snapshot.FindResource("1")!.Name);
        Assert.Equal((1, 1), (gantt.Find("1")!.Assignments.Length, project.Duties.Count));
        member.Name = "A3";
        Assert.Equal("A3", gantt.Snapshot.FindResource("1")!.Name);
    }

    [Fact]
    public void AnItemReplacedWithTheSameValuesIsTheOneThatComesBackWithTheUndoOfADelete()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))], Members = [new Member { Id = 1, Name = "A" }] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var job = Item(1, "a", Nov(2), Nov(3));
        var member = new Member { Id = 1, Name = "A" };
        project.Jobs[0] = job;
        project.Members[0] = member;

        gantt.Delete(["1"]);
        gantt.DeleteResources(["1"]);
        gantt.Undo();
        gantt.Undo();

        Assert.Same(job, Assert.Single(project.Jobs));
        Assert.Same(member, Assert.Single(project.Members));
    }

    [Fact]
    public void WhatComesBackGetsANewItemWhenItsOldOneIsInTheListForAnother()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(2), Nov(3)), Item(3, "c", Nov(2), Nov(3))],
            Steps = [new Step { From = 1, To = 2 }],
            Members = [new Member { Id = 1, Name = "A" }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var (task, dependency, resource) = (gantt.Find("3")!, gantt.Snapshot.Dependencies[0], gantt.Snapshot.FindResource("1")!);
        var (job, step, member) = (project.Jobs[2], project.Steps[0], project.Members[0]);
        gantt.Delete(["3"]);
        gantt.Disconnect("1", "2");
        gantt.DeleteResources(["1"]);
        (job.Id, step.To, member.Id) = (4, 4, 2);
        project.Jobs.Add(job);
        project.Steps.Add(step);
        project.Members.Add(member);

        gantt.Add(task);
        gantt.Connect(dependency);
        gantt.Add(resource);

        Assert.Equal([1, 2, 4, 3], project.Jobs.Select(static x => x.Id));
        Assert.Equal([(1, 4), (1, 2)], project.Steps.Select(static x => (x.From, x.To)));
        Assert.Equal([2, 1], project.Members.Select(static x => x.Id));
        Assert.Same(job, project.Jobs[2]);
        Assert.Same(step, project.Steps[0]);
        Assert.Same(member, project.Members[0]);
    }

    [Fact]
    public void RefreshTakesAnotherTaskItemWithTheSameIdAsTheSameTask()
    {
        var plan = new PlainPlan
        {
            Tasks =
            [
                new PlainTask { Id = 1, Name = "g", Begin = Nov(2), End = Nov(3) },
                new PlainTask { Id = 2, Name = "a", Begin = Nov(2), End = Nov(3), Parent = 1 }
            ]
        };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Name).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.Parent)));
        var events = new List<GanttChangedEventArgs>();
        gantt.Changed += (_, e) => events.Add(e);
        var group = new PlainTask { Id = 1, Name = "g", Begin = Nov(2), End = Nov(3) };
        plan.Tasks[0] = group;

        binding.Refresh();

        Assert.Equal(["1", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal("1", gantt.Find("2")!.ParentId);
        Assert.Equal(2, plan.Tasks.Count);
        Assert.Empty(events);
        group.Name = "g2";
        binding.Refresh();
        Assert.Equal("g2", gantt.Find("1")!.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParentAndItsChildSwappedInsideAnUpdateAreTakenInEitherOrder(bool childFirst)
    {
        var project = new Project { Jobs = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1)] };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs[childFirst ? 1 : 0].ParentId = childFirst ? null : 2;
            project.Jobs[childFirst ? 0 : 1].ParentId = childFirst ? 2 : null;
        }

        Assert.Equal(["2", "1"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal("2", gantt.Find("1")!.ParentId);
    }

    [Fact]
    public void RefreshTurnsAChainOfParentsUpsideDown()
    {
        var plan = new PlainPlan
        {
            Tasks =
            [
                new PlainTask { Id = 1, Name = "a", Begin = Nov(2), End = Nov(3) },
                new PlainTask { Id = 2, Name = "b", Begin = Nov(2), End = Nov(3), Parent = 1 },
                new PlainTask { Id = 3, Name = "c", Begin = Nov(2), End = Nov(3), Parent = 2 }
            ]
        };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Name).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.Parent)));
        plan.Tasks[0].Parent = 2;
        plan.Tasks[1].Parent = 3;
        plan.Tasks[2].Parent = null;

        binding.Refresh();

        Assert.Equal(["3", "2", "1"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal(("3", "2"), (gantt.Find("2")!.ParentId, gantt.Find("1")!.ParentId));
    }

    [Fact]
    public void ParentsThatMakeACycleAreStillRefused()
    {
        var plan = new PlainPlan
        {
            Tasks =
            [
                new PlainTask { Id = 1, Name = "a", Begin = Nov(2), End = Nov(3) },
                new PlainTask { Id = 2, Name = "b", Begin = Nov(2), End = Nov(3), Parent = 1 }
            ]
        };
        var gantt = new Gantt();
        var binding = gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Name(static x => x.Name).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.Parent)));
        plan.Tasks[0].Parent = 2;

        Assert.Throws<GanttException>(binding.Refresh);
        Assert.Equal([null, "1"], gantt.Snapshot.Tasks.Select(static x => x.ParentId));
    }

    [Fact]
    public void ATaskTakenWithItsAssignmentsKeepsItsDates()
    {
        var project = new Project { Members = [new Member { Id = 1, Name = "A" }] };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "half", WorkingTimes = [new GanttWorkingTime(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }], GanttCalendar.Default.Id);
        BindAll(gantt, project);
        gantt.Replace(gantt.Snapshot.FindResource("1")! with { CalendarId = "half" });
        var job = Item(2, "b", Nov(2), Nov(3));
        job.End = At(Nov(3), 12);

        using (gantt.BeginUpdate())
        {
            project.Jobs.Add(job);
            project.Duties.Add(new Duty { JobId = 2, MemberId = 1 });
        }

        Assert.Equal((At(Nov(3), 12), At(Nov(3), 12)), (gantt.Find("2")!.Finish, job.End));
        Assert.Equal(["1"], gantt.Find("2")!.Assignments.Select(static x => x.ResourceId));
    }

    [Fact]
    public void TheAssignmentsOfARemovedTaskLeaveWithItAndAnUnknownTaskIsRefused()
    {
        var project = new Project
        {
            Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 2, MemberId = 1 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, project);

        using (gantt.BeginUpdate())
        {
            project.Jobs.RemoveAt(1);
            project.Duties.Add(new Duty { JobId = 1, MemberId = 1 });
        }

        Assert.Equal(["1"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        Assert.Equal([1], project.Duties.Select(static x => x.JobId));
        Assert.Throws<GanttException>(() => project.Duties.Add(new Duty { JobId = 9, MemberId = 1 }));
    }

    [Fact]
    public void AReadOnlyObservableListFollowsTheCollectionBehindIt()
    {
        var inner = new ObservableCollection<Job>([Item(1, "a", Nov(2), Nov(3))]);
        var view = new Viewer { Jobs = new ReadOnlyObservableCollection<Job>(inner) };
        var gantt = new Gantt();
        gantt.Bind(view, static b => b.Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End)));

        GanttException? refused = null;
        void TryAdd(object? sender, GanttChangedEventArgs e)
        {
            gantt.Changed -= TryAdd;
            refused = Assert.Throws<GanttException>(() => gantt.Add(Task("4", Nov(4), Nov(4))));
        }

        gantt.Changed += TryAdd;
        inner.Add(Item(2, "b", Nov(4), Nov(5)));
        Assert.NotNull(refused);
        Assert.Throws<GanttException>(() => gantt.Add(Task("3", Nov(4), Nov(4))));
        inner.RemoveAt(0);

        Assert.Equal(["2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void RemovingAGroupFromAReadOnlyListWhileItsSubtasksStayIsRefused()
    {
        var inner = new ObservableCollection<Job>([Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1)]);
        var view = new Viewer { Jobs = new ReadOnlyObservableCollection<Job>(inner) };
        var gantt = new Gantt();
        gantt.Bind(view, static b => b.Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.ParentId)));

        Assert.Throws<GanttException>(() => inner.RemoveAt(0));

        Assert.Equal(["1", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void AChangeMadeInsideChangedIsTakenAfterIt()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindAll(gantt, project);
        var changed = 0;
        gantt.Changed += (_, _) =>
        {
            changed++;
            if (project.Jobs[1].Title == "b")
            {
                project.Jobs[1].Title = "y";
            }
        };

        project.Jobs[0].Title = "x";

        Assert.Equal(("x", "y", 2), (gantt.Find("1")!.Name, gantt.Find("2")!.Name, changed));
    }

    [Fact]
    public void DisposingStopsTheIntake()
    {
        var project = new Project { Jobs = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        var binding = BindAll(gantt, project);

        binding.Dispose();
        project.Jobs[0].Title = "x";
        project.Jobs.Add(Item(2, "b", Nov(4), Nov(5)));
        project.Jobs = [];

        Assert.Equal(["a"], gantt.Snapshot.Tasks.Select(static x => x.Name));
    }

    [Fact]
    public void ConstraintsAreReadFromTwoPropertiesAndWrittenBack()
    {
        var job = Item(1, "a", Nov(2), Nov(3));
        job.Limit = GanttConstraintType.StartNoEarlierThan;
        job.LimitDate = S(Nov(9));
        var project = new Project { Jobs = [job] };
        var gantt = new Gantt();
        gantt.Bind(project, static b => b.Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Constraint(static x => x.Limit, static x => x.LimitDate)));
        Assert.Equal(new GanttConstraint(GanttConstraintType.StartNoEarlierThan, S(Nov(9))), gantt.Find("1")!.Constraint);

        job.LimitDate = S(Nov(16));
        Assert.Equal((S(Nov(16)), F(Nov(17))), (job.Begin, job.End));

        gantt.Replace(gantt.Find("1")! with { Constraint = new GanttConstraint(GanttConstraintType.MustFinishOn, F(Nov(20))) });
        Assert.Equal((GanttConstraintType.MustFinishOn, F(Nov(20))), (job.Limit, job.LimitDate));
        Assert.Equal((S(Nov(19)), F(Nov(20))), (job.Begin, job.End));

        gantt.Replace(gantt.Find("1")! with { Constraint = null });
        Assert.Null(job.Limit);
        Assert.Null(job.LimitDate);
    }

    [Fact]
    public void DatesTheConstraintBringsBackAreWrittenBackWithoutAChange()
    {
        var job = Item(1, "a", Nov(9), Nov(10));
        job.Limit = GanttConstraintType.StartNoEarlierThan;
        job.LimitDate = S(Nov(9));
        var project = new Project { Jobs = [job] };
        var gantt = new Gantt();
        gantt.Bind(project, static b => b.Tasks(static x => x.Jobs, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Constraint(static x => x.Limit, static x => x.LimitDate)));
        var version = gantt.Snapshot.Version;
        var changed = 0;
        gantt.Changed += (_, _) => changed++;

        using (gantt.BeginUpdate())
        {
            job.Begin = S(Nov(3));
            job.End = F(Nov(4));
        }

        Assert.Equal((S(Nov(9)), F(Nov(10))), (job.Begin, job.End));
        Assert.Equal((version, 0), (gantt.Snapshot.Version, changed));
    }

    [Fact]
    public void AnItemWithOnlyOneConstraintPropertyHasNoConstraintAndKeepsIt()
    {
        var card = new Card { Key = "a", Begin = Nov(2), End = Nov(3), Rule = GanttConstraintType.StartNoEarlierThan };
        var board = new Board { Cards = [card] };
        var gantt = new Gantt();
        gantt.Bind(board, static b => b.Tasks(static x => x.Cards, static t => t.Id(static x => x.Key).Start(static x => x.Begin).Finish(static x => x.End).Constraint(static x => x.Rule, static x => x.RuleDate)));

        gantt.Shift("a", 1);

        Assert.Null(gantt.Find("a")!.Constraint);
        Assert.Equal((Nov(3), Nov(4), GanttConstraintType.StartNoEarlierThan), (card.Begin, card.End, card.Rule));

        card.RuleDate = Nov(9);

        Assert.Equal((Nov(9), Nov(10)), (card.Begin, card.End));
    }

    [Fact]
    public void ChangingTheKindPlacesTheDatesAndTheConstraintOnTheSidesOfTheNewKind()
    {
        var card = new Card { Key = "a", Begin = Nov(2), End = Nov(2), Rule = GanttConstraintType.StartNoEarlierThan, RuleDate = Nov(2) };
        var board = new Board { Cards = [card] };
        var gantt = new Gantt();
        gantt.Bind(board, static b => b.Tasks(static x => x.Cards, static t => t.Id(static x => x.Key).Kind(static x => x.Kind).Start(static x => x.Begin).Finish(static x => x.End).Constraint(static x => x.Rule, static x => x.RuleDate)));

        card.Kind = GanttTaskKind.Milestone;

        var milestone = gantt.Find("a")!;
        Assert.Equal((GanttTaskKind.Milestone, F(Nov(2)), F(Nov(2)), F(Nov(2))), (milestone.Kind, milestone.Start, milestone.Finish, milestone.Constraint?.Date));

        card.Kind = GanttTaskKind.Task;

        var task = gantt.Find("a")!;
        Assert.Equal((GanttTaskKind.Task, S(Nov(2)), F(Nov(2)), S(Nov(2))), (task.Kind, task.Start, task.Finish, task.Constraint?.Date));
    }

    [Fact]
    public void TheStartAndTheConstraintKeepTheirTimesWhenOnlyTheFinishIsReadAgain()
    {
        var card = new Card { Key = "a", Begin = Nov(2), End = Nov(3), Rule = GanttConstraintType.StartNoEarlierThan, RuleDate = Nov(2) };
        var board = new Board { Cards = [card] };
        var gantt = new Gantt();
        gantt.Bind(board, static b => b.Tasks(static x => x.Cards, static t => t.Id(static x => x.Key).Start(static x => x.Begin).Finish(static x => x.End).Constraint(static x => x.Rule, static x => x.RuleDate)));
        gantt.Replace(gantt.Find("a")! with { Start = At(Nov(2), 13), Finish = At(Nov(3), 12), Constraint = new GanttConstraint(GanttConstraintType.StartNoEarlierThan, At(Nov(2), 13)) });

        card.End = Nov(4);

        var task = gantt.Find("a")!;
        Assert.Equal((At(Nov(2), 13), F(Nov(4)), At(Nov(2), 13)), (task.Start, task.Finish, task.Constraint?.Date));
    }

    [Fact]
    public void ATaskReplacedWithAnotherItemTogetherWithItsAssignmentsKeepsTheDatesOfTheItem()
    {
        var project = new Project
        {
            Jobs = [Item(2, "b", Nov(2), Nov(3))],
            Members = [new Member { Id = 1, Name = "A" }],
            Duties = [new Duty { JobId = 2, MemberId = 1 }]
        };
        var gantt = new Gantt();
        gantt.SetCalendars([GanttCalendar.Default, new GanttCalendar { Id = "half", WorkingTimes = [new GanttWorkingTime(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }], GanttCalendar.Default.Id);
        BindAll(gantt, project);
        gantt.Replace(gantt.Snapshot.FindResource("1")! with { CalendarId = "half" });
        var job = Item(2, "b", Nov(2), Nov(4));
        job.End = At(Nov(4), 12);

        using (gantt.BeginUpdate())
        {
            project.Jobs[0] = job;
            project.Duties[0] = new Duty { JobId = 2, MemberId = 1 };
        }

        Assert.Equal((At(Nov(4), 12), At(Nov(4), 12)), (gantt.Find("2")!.Finish, job.End));
        Assert.Equal(["1"], gantt.Find("2")!.Assignments.Select(static x => x.ResourceId));
    }

    private static Job Item(int id, string title, DateOnly begin, DateOnly end, int? parent = null, int order = 0) =>
        new() { Id = id, Title = title, Begin = S(begin), End = F(end), ParentId = parent, Order = order };

    private static PlainTask Plain(int id, DateOnly begin, DateOnly end) => new() { Id = id, Begin = begin, End = end };

    private static GanttBinding<Project> BindAll(Gantt gantt, Project project, bool order = false, bool units = false) =>
        gantt.Bind(project, b => b
            .Resources(static x => x.Members, static r => r.Id(static x => x.Id).Name(static x => x.Name))
            .Tasks(static x => x.Jobs, t =>
            {
                t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.ParentId);
                if (order)
                {
                    t.Order(static x => x.Order);
                }
            })
            .Dependencies(static x => x.Steps, static d => d.Predecessor(static x => x.From).Successor(static x => x.To).Lag(static x => x.Lag))
            .Assignments(static x => x.Duties, a =>
            {
                a.Task(static x => x.JobId).Resource(static x => x.MemberId);
                if (units)
                {
                    a.Units(static x => x.Units);
                }
            }));

    private abstract class Notifier : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private sealed class Project : Notifier
    {
        public ObservableCollection<Job> Jobs { get; set => Set(ref field, value); } = [];

        public ObservableCollection<Step> Steps { get; set => Set(ref field, value); } = [];

        public ObservableCollection<Member> Members { get; set => Set(ref field, value); } = [];

        public ObservableCollection<Duty> Duties { get; set => Set(ref field, value); } = [];

        public ObservableCollection<PlainDuty> PlainDuties { get; set => Set(ref field, value); } = [];
    }

    private sealed class Job : Notifier
    {
        public int Id { get; set => Set(ref field, value); }

        public string Title { get; set => Set(ref field, value); } = string.Empty;

        public DateTime Begin { get; set => Set(ref field, value); }

        public DateTime End { get; set => Set(ref field, value); }

        public int? ParentId { get; set => Set(ref field, value); }

        public int Order { get; set => Set(ref field, value); }

        public string? Memo { get; set => Set(ref field, value); }

        public GanttConstraintType? Limit { get; set => Set(ref field, value); }

        public DateTime? LimitDate { get; set => Set(ref field, value); }
    }

    private sealed class Step : Notifier
    {
        public int From { get; set => Set(ref field, value); }

        public int To { get; set => Set(ref field, value); }

        public int Lag { get; set => Set(ref field, value); }
    }

    private sealed class Member : Notifier
    {
        public int Id { get; set => Set(ref field, value); }

        public string Name { get; set => Set(ref field, value); } = string.Empty;
    }

    private sealed class Duty : Notifier
    {
        public int JobId { get; set => Set(ref field, value); }

        public int MemberId { get; set => Set(ref field, value); }

        public int Units { get; set => Set(ref field, value); } = 100;
    }

    private sealed class PlainDuty
    {
        public int JobId { get; set; }

        public int MemberId { get; set; }

        public int Units { get; set; } = 100;
    }

    private sealed class Board
    {
        public ObservableCollection<Card> Cards { get; set; } = [];
    }

    private sealed class Card : Notifier
    {
        public string? Key { get; set => Set(ref field, value); }

        public DateOnly Begin { get; set => Set(ref field, value); }

        public DateOnly End { get; set => Set(ref field, value); }

        public GanttConstraintType? Rule { get; set => Set(ref field, value); }

        public DateOnly? RuleDate { get; set => Set(ref field, value); }

        public GanttTaskKind Kind { get; set => Set(ref field, value); }
    }

    private sealed class Viewer
    {
        public required ReadOnlyObservableCollection<Job> Jobs { get; init; }
    }

    private sealed class PlainPlan
    {
        public List<PlainTask> Tasks { get; set; } = [];
    }

    private sealed class PlainTask
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }

        public DateOnly? Due { get; set; }

        public int? Parent { get; set; }
    }
}
