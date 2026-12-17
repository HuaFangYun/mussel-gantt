namespace MusselGantt;

using System.Collections.ObjectModel;

using static MusselGantt.TestData;

public sealed class BindingTests
{
    [Fact]
    public void BindingReadsTheItemsInTheOrderOfTheirNumbers()
    {
        var plan = new Plan
        {
            Tasks =
            [
                Item(2, "b", Nov(4), Nov(5), order: 1),
                Item(1, "a", Nov(2), Nov(3), order: 0),
                Item(3, "c", Nov(2), Nov(2), 1, order: 5),
                Item(4, "d", Nov(3), Nov(3), 1, order: 5)
            ]
        };
        var gantt = new Gantt();

        BindTasks(gantt, plan, order: true);

        Assert.Equal(["1", "3", "4", "2"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal("1", gantt.Find("4")!.ParentId);
        Assert.Equal((S(Nov(2)), F(Nov(3)), "a"), (gantt.Find("1")!.Start, gantt.Find("1")!.Finish, gantt.Find("1")!.Name));
        Assert.False(gantt.CanUndo);
        Assert.False(gantt.IsModified);
        Assert.Equal([5, 5], plan.Tasks.Skip(2).Select(static x => x.Order));
    }

    [Fact]
    public void BindingWritesBackTheGroupsAndThePushedTasks()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "g", Nov(20), Nov(19)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "b", Nov(2), Nov(2))],
            Links = [new PlanLink { From = 2, To = 3 }]
        };
        var gantt = new Gantt();

        gantt.Bind(plan, static b => ListTasks(b).Dependencies(static x => x.Links, static d => d.Predecessor(static x => x.From).Successor(static x => x.To)));

        Assert.Equal((S(Day(11, 2)), F(Day(11, 3))), (plan.Tasks[0].Begin, plan.Tasks[0].End));
        Assert.Equal(S(Day(11, 4)), plan.Tasks[2].Begin);
    }

    [Fact]
    public void AChangeIsWrittenToTheItemBeforeChangedWithTheTime()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3))] };
        plan.Tasks[0].Begin = At(Nov(2), 9, 30);
        var gantt = new Gantt();
        BindTasks(gantt, plan);
        DateTime? seen = null;
        gantt.Changed += (_, _) => seen = plan.Tasks[0].Begin;

        gantt.SetDates("1", At(Nov(4), 13), F(Nov(5)));

        Assert.Equal(At(Nov(4), 13), seen);
        Assert.Equal(F(Nov(5)), plan.Tasks[0].End);
        gantt.Undo();
        Assert.Equal(At(Nov(2), 9, 30), plan.Tasks[0].Begin);
    }

    [Fact]
    public void ATaskAddedByTheApiBecomesANewItemAfterItsPreviousSibling()
    {
        var plan = new Plan { Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "k", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        gantt.Add(Task("7", Nov(6), Nov(6), "1"));

        Assert.Equal([1, 2, 7, 3], plan.Tasks.Select(static x => x.Id));
        Assert.Equal(("7", 1), (plan.Tasks[2].Title, plan.Tasks[2].ParentId));
    }

    [Fact]
    public void AnIdThatTheItemCannotHoldIsRefused()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        Assert.Throws<GanttException>(() => gantt.Add(Task("x", Nov(2), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.Add(Task("007", Nov(2), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.RenameTask("1", "y"));
        Assert.Single(plan.Tasks);
        Assert.Equal(["1"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ANewIdComesFromTheItemThatCreateMakes()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3))] };
        var made = new List<PlanTask>();
        var gantt = new Gantt();
        BindTasks(gantt, plan, () =>
        {
            made.Add(new PlanTask { Id = -1 - made.Count });
            return made[^1];
        });

        var id = gantt.NewTaskId();
        gantt.Add(Task(id, Nov(4), Nov(4)));

        Assert.Equal("-1", id);
        Assert.Same(Assert.Single(made), plan.Tasks[1]);
        Assert.Equal((-1, "-1"), (made[0].Id, made[0].Title));
    }

    [Fact]
    public void ANewItemWithoutAnIdOrWithAUsedIdIsRefused()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3))] };
        var ids = new Queue<int>([0, 1]);
        var gantt = new Gantt();
        BindTasks(gantt, plan, () => new PlanTask { Id = ids.Dequeue() });

        var empty = Assert.Throws<GanttException>(gantt.NewTaskId);
        var used = Assert.Throws<GanttException>(gantt.NewTaskId);

        Assert.Equal(GanttReasonKind.NotAllowed, empty.Reason!.Kind);
        Assert.Equal(GanttReasonKind.NotAllowed, used.Reason!.Kind);
    }

    [Fact]
    public void StringAndGuidIdsAreMadeForItemsWithoutThem()
    {
        var named = new Named { Items = [new NamedTask { Begin = Nov(2), End = Nov(3) }] };
        var guid = new Guided { Items = [new GuidTask { Begin = Nov(2), End = Nov(3) }] };
        var first = new Gantt();
        var second = new Gantt();

        first.Bind(named, static b => b.Tasks(static x => x.Items, static t => t.Id(static x => x.Key).Start(static x => x.Begin).Finish(static x => x.End)));
        second.Bind(guid, static b => b.Tasks(static x => x.Items, static t => t.Id(static x => x.Key).Start(static x => x.Begin).Finish(static x => x.End)));

        Assert.Equal(16, named.Items[0].Key!.Length);
        Assert.Equal(named.Items[0].Key, first.Snapshot.Tasks[0].Id);
        Assert.NotEqual(Guid.Empty, guid.Items[0].Key);
        Assert.Equal(guid.Items[0].Key.ToString("D"), second.Snapshot.Tasks[0].Id);
        Assert.Equal(Guid.Empty.ToString("D").Length, second.NewTaskId().Length);
    }

    [Fact]
    public void DeletingRemovesTheItemsAndUndoPutsTheSameItemsBack()
    {
        var plan = new Plan { Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "k", Nov(4), Nov(5))] };
        var items = plan.Tasks.ToArray();
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        gantt.Delete(["1"]);

        Assert.Equal([items[2]], plan.Tasks);
        gantt.Undo();
        Assert.Equal(items, plan.Tasks);
        gantt.Redo();
        Assert.Equal([items[2]], plan.Tasks);
    }

    [Fact]
    public void MovingWithoutNumbersMovesTheItemWithItsSubtasks()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "h", Nov(4), Nov(5)), Item(4, "b", Nov(4), Nov(5), 3)]
        };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        gantt.Move("3", null, "1");

        Assert.Equal([3, 4, 1, 2], plan.Tasks.Select(static x => x.Id));
        gantt.Move("4", "1");
        Assert.Equal([3, 1, 2, 4], plan.Tasks.Select(static x => x.Id));
        Assert.Equal(1, plan.Tasks[3].ParentId);
        gantt.Undo();
        gantt.Undo();
        Assert.Equal([1, 2, 3, 4], plan.Tasks.Select(static x => x.Id));
        gantt.Add(Task("5", Nov(2), Nov(2), "1"));
        gantt.MoveUp("5");
        Assert.Equal([1, 5, 2, 3, 4], plan.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void MovingInAListNotGroupedByParentMovesOnlyTheItem()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "h", Nov(4), Nov(5)), Item(3, "a", Nov(2), Nov(3), 1), Item(4, "b", Nov(4), Nov(5), 2), Item(5, "c", Nov(2), Nov(3), 1), Item(6, "d", Nov(4), Nov(5), 2)]
        };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        gantt.Move("2", null, "1");

        Assert.Equal([2, 1, 3, 4, 5, 6], plan.Tasks.Select(static x => x.Id));
        gantt.Move("5", "2", "4");
        Assert.Equal([2, 5, 1, 3, 4, 6], plan.Tasks.Select(static x => x.Id));
        Assert.Equal(["2", "5", "4", "6", "1", "3"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void SeveralMovesInAnUpdateKeepTheSubtasksUnderTheirGroups()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "k", Nov(2), Nov(3)), Item(2, "l", Nov(2), Nov(3)), Item(3, "g", Nov(4), Nov(5)), Item(4, "a", Nov(4), Nov(5), 3), Item(5, "b", Nov(4), Nov(5), 3), Item(6, "c", Nov(4), Nov(5), 3)]
        };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        using (gantt.BeginUpdate())
        {
            gantt.Move("1", "3");
            gantt.Move("3", null, "2");
            gantt.Move("5", null);
            gantt.Add(Task("7", Nov(4), Nov(4), "3"), "6");
        }

        Assert.Equal(["3", "4", "7", "6", "1", "2", "5"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([3, 4, 7, 6, 1, 2, 5], plan.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ASubtaskThatMovesInsideAMovedGroupGoesWithTheGroup()
    {
        var plan = new Plan { Tasks = [Item(1, "k", Nov(2), Nov(3)), Item(2, "g", Nov(2), Nov(3)), Item(3, "a", Nov(2), Nov(3), 2), Item(4, "b", Nov(2), Nov(3), 2)] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        using (gantt.BeginUpdate())
        {
            gantt.Move("3", "2");
            gantt.Move("2", null, "1");
        }

        Assert.Equal([2, 4, 3, 1], plan.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ASubtaskMovedAboveItsGroupThatThenMovesUnderItComesBeforeTheGroup()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), 1), Item(3, "b", Nov(2), Nov(3), 1), Item(4, "c", Nov(2), Nov(3), 3), Item(5, "d", Nov(2), Nov(3), 1), Item(6, "e", Nov(2), Nov(3))]
        };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        using (gantt.BeginUpdate())
        {
            gantt.Move("3", null, "1");
            gantt.Indent("1");
        }

        Assert.Equal(["3", "4", "1", "2", "5", "6"], gantt.Snapshot.Tasks.Select(static x => x.Id));
        Assert.Equal([3, 4, 1, 2, 5, 6], plan.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ATaskAddedAfterATaskThatMovesInTheSameUpdateFollowsIt()
    {
        var plan = new Plan { Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "h", Nov(4), Nov(5)), Item(3, "a", Nov(4), Nov(5), 2), Item(4, "k", Nov(6), Nov(6))] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        using (gantt.BeginUpdate())
        {
            gantt.Move("4", "1");
            gantt.Add(Task("5", Nov(9), Nov(9), "1"));
        }

        Assert.Equal([1, 4, 5, 2, 3], plan.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ATaskMovedUnderAGroupFollowsItsNewParent()
    {
        var plan = new Plan { Tasks = [Item(1, "g", Nov(2), Nov(3)), Item(2, "h", Nov(4), Nov(5)), Item(3, "k", Nov(6), Nov(6))] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);

        gantt.Move("3", "1");

        Assert.Equal([1, 3, 2], plan.Tasks.Select(static x => x.Id));
        Assert.Equal(1, plan.Tasks[1].ParentId);
    }

    [Fact]
    public void MovingWithNumbersRenumbersOnlyTheTwoGroups()
    {
        var plan = new Plan
        {
            Tasks =
            [
                Item(1, "g", Nov(2), Nov(3), order: 0),
                Item(2, "a", Nov(2), Nov(3), 1, order: 3),
                Item(3, "b", Nov(2), Nov(3), 1, order: 7),
                Item(4, "h", Nov(4), Nov(5), order: 1),
                Item(5, "c", Nov(4), Nov(5), 4, order: 9),
                Item(6, "k", Nov(4), Nov(5), order: 4)
            ]
        };
        var items = plan.Tasks.ToArray();
        var gantt = new Gantt();
        BindTasks(gantt, plan, order: true);

        gantt.Move("2", "4");

        Assert.Equal(items, plan.Tasks);
        Assert.Equal([0, 1, 0, 1, 0, 4], plan.Tasks.Select(static x => x.Order));
        Assert.Equal(4, plan.Tasks[1].ParentId);
    }

    [Fact]
    public void AReadOnlyListCannotAddOrRemoveTasks()
    {
        var plan = new ReadOnlyPlan { Tasks = new ReadOnlyCollection<PlanTask>([Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))]) };
        var gantt = new Gantt();
        gantt.Bind(plan, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End)));

        Assert.Throws<GanttException>(() => gantt.Add(Task("3", Nov(2), Nov(2))));
        Assert.Throws<GanttException>(() => gantt.Delete(["1"]));
        var preview = gantt.Preview(static editor => editor.DeleteTasks(["2"]));
        gantt.SetDates("1", S(Nov(9)), F(Nov(10)));

        Assert.Equal(GanttReasonKind.NotAllowed, preview.Refusal!.Kind);
        Assert.False(gantt.CanChangeTasks);
        Assert.Equal(S(Nov(9)), plan.Tasks[0].Begin);
        Assert.Equal(2, gantt.Snapshot.Tasks.Length);
    }

    [Fact]
    public void LoadingJsonOrBindingAgainIsRefusedWhileBound()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3))] };
        var gantt = new Gantt();
        var binding = BindTasks(gantt, plan);
        var json = new Gantt().ToJson();

        Assert.Throws<InvalidOperationException>(() => gantt.LoadJson(json));
        Assert.Throws<InvalidOperationException>(() => BindTasks(gantt, plan));
        binding.Dispose();
        gantt.LoadJson(json);
        gantt.Add(Task("x", Nov(2), Nov(2)));

        Assert.Single(plan.Tasks);
    }

    [Fact]
    public void BindingInsideAnUpdateIsRefused()
    {
        var gantt = new Gantt();

        using (gantt.BeginUpdate())
        {
            Assert.Throws<InvalidOperationException>(() => BindTasks(gantt, new Plan()));
        }
    }

    [Fact]
    public void WrongItemsLeaveTheGanttAsItWas()
    {
        var gantt = Create(Task("x", Nov(2), Nov(2)));

        Refused(gantt, Item(1, "a", Nov(2), Nov(3)), Item(1, "b", Nov(2), Nov(3)));
        Refused(gantt, Item(1, "a", Nov(2), Nov(3), 9));
        Refused(gantt, Item(1, "a", Nov(2), Nov(3), 2), Item(2, "b", Nov(2), Nov(3), 1));
        Refused(gantt, Item(1, "a", Nov(3), Nov(2)));
        Refused(gantt, new PlanTask { Begin = S(Nov(2)), End = F(Nov(2)) });

        Assert.Equal(["x"], gantt.Snapshot.Tasks.Select(static x => x.Id));

        static void Refused(Gantt gantt, params PlanTask[] items) =>
            Assert.Throws<GanttException>(() => gantt.Bind(new Plan { Tasks = [.. items] }, static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.ParentId))));
    }

    [Fact]
    public void MissingOrWrongPropertiesAreReportedWhenBinding()
    {
        Refused<InvalidOperationException>(static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id).Start(static x => x.Begin)));
        Refused<ArgumentException>(static b => b.Tasks(static x => x.Tasks, static t => t.Id(static x => x.Id + 1)));
        Refused<ArgumentException>(static b => b.Tasks(static x => x.Tasks, static t => t.Name(static x => x.Fixed)));
        Refused<ArgumentException>(static b => b.Tasks(static x => x.Tasks, static t => t.Progress(static x => x.Small)));
        Refused<InvalidOperationException>(static b => b.Dependencies(static x => x.Links, static d => d.Predecessor(static x => x.From)));
        Refused<InvalidOperationException>(static b => b.Resources(static x => x.People, static r => r.Name(static x => x.Name)));
        Refused<InvalidOperationException>(static b => b.Assignments(static x => x.Assignments, static a => a.Task(static x => x.Task)));
        Refused<InvalidOperationException>(static b => b.Resources(static x => x.People, static r => r.Id(static x => x.Id)).Resources(static x => x.People, static r => r.Id(static x => x.Id)));

        static void Refused<TException>(Action<GanttBindingLists<Plan>> lists)
            where TException : Exception
        {
            var gantt = new Gantt();
            Assert.Throws<TException>(() => gantt.Bind(new Plan(), lists));
            gantt.LoadJson(gantt.ToJson());
        }
    }

    [Fact]
    public void DependenciesAreAddedRemovedAndChangedOnTheItems()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5)), Item(3, "c", Nov(4), Nov(5))], Links = [new PlanLink { From = 1, To = 2 }] };
        var first = plan.Links[0];
        var gantt = new Gantt();
        BindAll(gantt, plan);

        gantt.Connect(Link("2", "3", GanttDependencyType.StartToStart, 2, GanttLagUnit.CalendarDays));
        gantt.Replace(Link("1", "2", lag: 1));
        gantt.Disconnect("1", "2");

        var added = Assert.Single(plan.Links);
        Assert.Equal((2, 3, GanttDependencyType.StartToStart, 2, GanttLagUnit.CalendarDays), (added.From, added.To, added.Type, added.Lag, added.Unit));
        gantt.Undo();
        Assert.Same(first, plan.Links[1]);
        Assert.Equal(1, first.Lag);
        gantt.Undo();
        Assert.Equal(0, first.Lag);
    }

    [Fact]
    public void AssignmentsFollowTheResourcesOfTheTasks()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))],
            People = [new Person { Id = 10, Name = "Ann" }, new Person { Id = 11, Name = "Bob" }],
            Assignments = [new Assignment { Task = 1, PersonId = 10 }]
        };
        var first = plan.Assignments[0];
        var gantt = new Gantt();
        BindAll(gantt, plan);

        Assert.Equal(["10"], gantt.Find("1")!.Assignments.Select(static x => x.ResourceId));
        gantt.Replace(gantt.Find("1")! with { Assignments = [new("11"), new("10")] });
        Assert.Equal([(1, 11), (1, 10)], plan.Assignments.Select(static x => (x.Task, x.PersonId)));
        Assert.Same(first, plan.Assignments[1]);
        gantt.Replace(gantt.Find("2")! with { Assignments = [new("10")] });
        gantt.Delete(["1"]);
        Assert.Equal([(2, 10)], plan.Assignments.Select(static x => (x.Task, x.PersonId)));
        gantt.Undo();
        Assert.Contains(first, plan.Assignments);
        Assert.Equal(3, plan.Assignments.Count);
    }

    [Fact]
    public void TheAssignmentItemsComeBackAfterAnotherChangeOfTheirTask()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "a", Nov(2), Nov(3))],
            People = [new Person { Id = 10, Name = "Ann" }],
            Assignments = [new Assignment { Task = 1, PersonId = 10 }]
        };
        var assignment = plan.Assignments[0];
        var gantt = new Gantt();
        BindAll(gantt, plan);

        gantt.Replace(gantt.Find("1")! with { Name = "b" });
        gantt.Delete(["1"]);
        Assert.Empty(plan.Assignments);
        gantt.Undo();

        Assert.Same(assignment, Assert.Single(plan.Assignments));
    }

    [Fact]
    public void ATaskAddedAgainAfterARenameGetsItsOwnItem()
    {
        var plan = new Plan { Tasks = [Item(1, "a", Nov(2), Nov(3)), Item(2, "b", Nov(4), Nov(5))] };
        var gantt = new Gantt();
        BindTasks(gantt, plan);
        var task = gantt.Find("1")!;
        gantt.RenameTask("1", "3");

        gantt.Add(task);

        Assert.Equal([3, 2, 1], plan.Tasks.Select(static x => x.Id));
        Assert.Equal(["3", "2", "1"], gantt.Snapshot.Tasks.Select(static x => x.Id));
    }

    [Fact]
    public void ResourcesAreAddedRenamedAndRemovedOnTheItems()
    {
        var plan = new Plan
        {
            Tasks = [Item(1, "a", Nov(2), Nov(3))],
            People = [new Person { Id = 10, Name = "Ann" }],
            Assignments = [new Assignment { Task = 1, PersonId = 10 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, plan);

        gantt.Add(new GanttResource { Id = "12", Name = "Cid", Color = "#ff0000" });
        gantt.Replace(new GanttResource { Id = "10", Name = "Anne" });
        gantt.RenameResource("10", "20");

        Assert.Equal([(20, "Anne"), (12, "Cid")], plan.People.Select(static x => (x.Id, x.Name)));
        Assert.Equal("#ff0000", plan.People[1].Color);
        Assert.Equal(20, plan.Assignments[0].PersonId);
        gantt.DeleteResources(["20"]);
        Assert.Single(plan.People);
        Assert.Empty(plan.Assignments);
    }

    [Fact]
    public void RenamingATaskRewritesItsItemAndTheItemsThatPointAtIt()
    {
        var plan = new Plan
        {
            Tasks = [Item(-1, "g", Nov(2), Nov(3)), Item(2, "a", Nov(2), Nov(3), -1), Item(3, "b", Nov(4), Nov(5))],
            Links = [new PlanLink { From = -1, To = 3 }],
            People = [new Person { Id = 10, Name = "Ann" }],
            Assignments = [new Assignment { Task = -1, PersonId = 10 }]
        };
        var gantt = new Gantt();
        BindAll(gantt, plan);

        gantt.RenameTask("-1", "1");

        Assert.Equal((1, 1, 1, 1), (plan.Tasks[0].Id, plan.Tasks[1].ParentId, plan.Links[0].From, plan.Assignments[0].Task));
        gantt.SetDates("2", S(Nov(9)), F(Nov(9)));
        Assert.Equal(S(Nov(9)), plan.Tasks[0].Begin);
    }

    private static PlanTask Item(int id, string title, DateOnly begin, DateOnly end, int? parent = null, int order = 0) =>
        new() { Id = id, Title = title, Begin = S(begin), End = F(end), ParentId = parent, Order = order };

    private static GanttBinding<Plan> BindTasks(Gantt gantt, Plan plan, Func<PlanTask>? create = null, bool order = false) =>
        gantt.Bind(plan, b => ListTasks(b, create, order));

    private static GanttBinding<Plan> BindAll(Gantt gantt, Plan plan) =>
        gantt.Bind(plan, static b => ListTasks(b)
            .Resources(static x => x.People, static r => r.Id(static x => x.Id).Name(static x => x.Name).Color(static x => x.Color))
            .Dependencies(static x => x.Links, static d => d.Predecessor(static x => x.From).Successor(static x => x.To).Type(static x => x.Type).Lag(static x => x.Lag).LagUnit(static x => x.Unit))
            .Assignments(static x => x.Assignments, static a => a.Task(static x => x.Task).Resource(static x => x.PersonId)));

    private static GanttBindingLists<Plan> ListTasks(GanttBindingLists<Plan> lists, Func<PlanTask>? create = null, bool order = false) =>
        lists.Tasks(static x => x.Tasks, t =>
        {
            t.Id(static x => x.Id).Name(static x => x.Title).Start(static x => x.Begin).Finish(static x => x.End).Parent(static x => x.ParentId);
            if (order)
            {
                t.Order(static x => x.Order);
            }

            t.Create = create;
        });

    private sealed class Plan
    {
        public List<PlanTask> Tasks { get; set; } = [];

        public List<PlanLink> Links { get; set; } = [];

        public List<Person> People { get; set; } = [];

        public List<Assignment> Assignments { get; set; } = [];
    }

    private sealed class ReadOnlyPlan
    {
        public required ReadOnlyCollection<PlanTask> Tasks { get; init; }
    }

    private sealed class PlanTask
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public DateTime Begin { get; set; }

        public DateTime End { get; set; }

        public int? ParentId { get; set; }

        public int Order { get; set; }

        public string Fixed { get; } = string.Empty;

        public short Small { get; set; }
    }

    private sealed class PlanLink
    {
        public int From { get; set; }

        public int To { get; set; }

        public GanttDependencyType Type { get; set; }

        public int Lag { get; set; }

        public GanttLagUnit Unit { get; set; }
    }

    private sealed class Person
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Color { get; set; }
    }

    private sealed class Assignment
    {
        public int Task { get; set; }

        public int PersonId { get; set; }
    }

    private sealed class Named
    {
        public List<NamedTask> Items { get; set; } = [];
    }

    private sealed class NamedTask
    {
        public string? Key { get; set; }

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }
    }

    private sealed class Guided
    {
        public List<GuidTask> Items { get; set; } = [];
    }

    private sealed class GuidTask
    {
        public Guid Key { get; set; }

        public DateOnly Begin { get; set; }

        public DateOnly End { get; set; }
    }
}
