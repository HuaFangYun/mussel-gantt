namespace MusselGantt;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

public sealed class BindingParityTests
{
    private static readonly DateTime Monday = new(2026, 11, 2, 8, 0, 0);

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void TheListsAndTheGanttMatchAfterChangesOnBothSides(bool notifies, bool ordered)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var random = new RandomEdits(seed);
            var source = random.CreateGantt(16).Snapshot;
            var plan = new Plan(notifies, ordered, source);
            var gantt = new Gantt();
            gantt.SetCalendars(source.Calendars, source.Calendar.Id);
            var binding = plan.Bind(gantt);
            SnapshotAssert.SameLines(gantt.Snapshot.Tasks.Select(Describe), source.Tasks.Select(Describe), $"seed {seed}");
            AssertMatch(gantt, plan, $"seed {seed}");
            for (var step = 0; step < 60; step++)
            {
                var saved = plan.Save();
                var names = new List<string>();
                var refusal = Refused(() => Run(random, gantt, binding, plan, names));
                var context = $"seed {seed}, step {step}: {String.Join("; ", names)}{(refusal is null ? null : $" ({refusal})")}";
                if ((refusal is not null) && (Refused(() => Restore(gantt, binding, plan, saved)) is { } again))
                {
                    context = $"{context}, read again ({again})";
                    plan.Replace(saved);
                    binding.Refresh();
                }

                AssertMatch(gantt, plan, context);
            }

            AssertReadAgain(gantt, plan, $"seed {seed}");
        }
    }

    [Fact]
    public void DatesAreCalculatedAfterEveryListIsRead()
    {
        var gantt = new Gantt();
        gantt.SetCalendars(
            [
                GanttCalendar.Default,
                new GanttCalendar { Id = "every", WorkingTimes = [new(TimeSpan.Zero, TimeSpan.FromHours(24))], WeekDays = [] },
                new GanttCalendar { Id = "morning", WorkingTimes = [new(TimeSpan.FromHours(8), TimeSpan.FromHours(12))] }
            ],
            GanttCalendar.Default.Id);
        var friday = Monday.AddDays(4);
        var plan = new Plan(true, false, GanttSnapshot.Empty);
        plan.Members.Add(new Member(true) { Id = "r", Calendar = "morning" });
        plan.Jobs.Add(new Job(true) { Id = "a", Start = friday, Finish = friday.AddHours(4), Calendar = "every", Limit = GanttConstraintType.FinishNoEarlierThan, LimitDate = friday.AddDays(1) });
        plan.Duties.Add(new Duty(true) { JobId = "a", MemberId = "r", Units = 100 });

        plan.Bind(gantt);

        Assert.Equal((friday, friday.AddHours(4)), (gantt.Find("a")!.Start, gantt.Find("a")!.Finish));
        Assert.Equal((friday, friday.AddHours(4)), (plan.Jobs[0].Start, plan.Jobs[0].Finish));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WritesKeepTheListInTheOrderOfTheRowsAndUndoBringsTheSameItemsBack(bool ordered)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var random = new RandomEdits(seed);
            var source = random.CreateGantt(16).Snapshot;
            var plan = new Plan(true, ordered, source);
            var gantt = new Gantt();
            gantt.SetCalendars(source.Calendars, source.Calendar.Id);
            plan.Bind(gantt);
            for (var step = 0; step < 30; step++)
            {
                var names = new List<string>();
                using (gantt.BeginUpdate())
                {
                    for (var i = random.Next(4); i >= 0; i--)
                    {
                        var (name, run) = random.Create(gantt.Snapshot);
                        names.Add(name);
                        RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run));
                    }
                }

                var items = plan.Items.ToHashSet(ReferenceEqualityComparer.Instance);
                string[] ids = gantt.Snapshot.Tasks.IsEmpty ? [] : [random.Pick(gantt.Snapshot.Tasks).Id, random.Pick(gantt.Snapshot.Tasks).Id];
                var resourceIds = gantt.Snapshot.Resources.IsEmpty ? [] : new[] { random.Pick(gantt.Snapshot.Resources).Id };
                using (gantt.BeginUpdate())
                {
                    gantt.Delete([.. ids.Distinct()]);
                    gantt.DeleteResources(resourceIds);
                }

                gantt.Undo();

                var context = $"seed {seed}, step {step}: {String.Join("; ", names)}; delete {String.Join(", ", ids.Concat(resourceIds))}";
                Assert.True(items.SetEquals(plan.Items), context);
                AssertMatch(gantt, plan, context);
                if (!ordered)
                {
                    SnapshotAssert.SameLines(gantt.Snapshot.Tasks.Select(static x => x.Id), plan.Jobs.Select(static x => x.Id!), context);
                }
            }
        }
    }

    private static string? Refused(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (GanttException ex)
        {
            return ex.Message;
        }
    }

    private static void Run(RandomEdits random, Gantt gantt, GanttBinding<Plan> binding, Plan plan, List<string> names)
    {
        var count = random.Next(3) == 0 ? 1 + random.Next(4) : 1;
        using (count > 1 ? gantt.BeginUpdate() : null)
        {
            for (var i = 0; i < count; i++)
            {
                var kind = random.Next(10);
                if (kind < 2)
                {
                    var (name, run) = random.Create(gantt.Snapshot);
                    names.Add($"write {name}");
                    RandomEdits.Try(() => gantt.Write(null, GanttChangeOrigin.Api, run));
                }
                else if (kind == 2)
                {
                    names.Add("undo");
                    gantt.Undo();
                }
                else if (kind == 3)
                {
                    names.Add("redo");
                    gantt.Redo();
                }
                else
                {
                    Change(random, plan, names);
                }
            }

            if (!plan.Notifies)
            {
                binding.Refresh();
            }
        }
    }

    private static void Change(RandomEdits random, Plan plan, List<string> names)
    {
        var amount = random.Next(1000);
        var place = random.Next(1000);
        switch (random.Next(5))
        {
            case 0 or 1:
                ChangeJobs(random, plan, names, amount, place);
                break;
            case 2:
                ChangeSteps(random, plan, names, amount);
                break;
            case 3:
                ChangeMembers(random, plan, names, amount, place);
                break;
            default:
                ChangeDuties(random, plan, names, amount, place);
                break;
        }
    }

    private static void ChangeJobs(RandomEdits random, Plan plan, List<string> names, int amount, int place)
    {
        var jobs = plan.Jobs;
        if (jobs.Count < 6)
        {
            names.Add("add two tasks");
            jobs.Add(plan.NewJob(null, amount % 20));
            jobs.Insert(0, plan.NewJob(null, amount % 15));
            return;
        }

        var index = place % jobs.Count;
        var job = jobs[index];
        var other = random.Pick(jobs.ToList()).Id;
        var parent = amount % 3 == 0 ? null : other;
        switch (random.Next(12))
        {
            case 0 or 1:
                var added = plan.NewJob(parent, amount % 20);
                names.Add($"insert {added.Id} under {parent} at {index}");
                jobs.Insert(index, added);
                break;
            case 2:
                names.Add($"remove {job.Id} at {index}");
                jobs.RemoveAt(index);
                break;
            case 3:
                names.Add($"move {job.Id} from {index} to {amount % jobs.Count}");
                Move(jobs, index, amount % jobs.Count);
                break;
            case 4:
                names.Add($"replace {job.Id} at {index}");
                jobs[index] = job.Copy(x => x.Name = $"copy {amount}");
                break;
            case 5:
                var next = plan.NewJob(parent, amount % 20);
                names.Add($"replace {job.Id} with {next.Id} under {parent} at {index}");
                jobs[index] = next;
                break;
            case 6:
                names.Add($"name of {job.Id}");
                job.Name = $"name {amount}";
                break;
            case 7:
                names.Add($"finish of {job.Id}");
                job.Finish = job.Finish.AddDays(amount % 3);
                break;
            case 8 or 9:
                names.Add($"parent of {job.Id}: {parent}");
                job.Parent = parent;
                break;
            case 10:
                names.Add($"number of {job.Id}: {amount % 5}");
                job.Order = amount % 5;
                break;
            default:
                var id = amount % 5 == 0 ? other : plan.NewId();
                names.Add($"ID of {job.Id}: {id}");
                job.Id = id;
                break;
        }
    }

    private static void ChangeSteps(RandomEdits random, Plan plan, List<string> names, int amount)
    {
        var steps = plan.Steps;
        var from = random.Pick(plan.Jobs.ToList()).Id;
        var to = random.Pick(plan.Jobs.ToList()).Id;
        var index = steps.Count == 0 ? -1 : amount % steps.Count;
        switch (index < 0 ? 0 : random.Next(7))
        {
            case 0 or 1:
                names.Add($"link {from} to {to}");
                steps.Insert(index + 1, new Step(plan.Notifies) { From = from, To = to, Lag = amount % 3 });
                break;
            case 2:
                names.Add($"unlink {steps[index].From} and {steps[index].To}");
                steps.RemoveAt(index);
                break;
            case 3:
                names.Add($"replace the link of {steps[index].From} and {steps[index].To}");
                steps[index] = new Step(plan.Notifies) { From = steps[index].From, To = steps[index].To, Lag = amount % 4 };
                break;
            case 4:
                names.Add($"lag of {steps[index].From} and {steps[index].To}");
                steps[index].Lag = amount % 3;
                break;
            case 5:
                names.Add($"link of {steps[index].From} and {steps[index].To} from {from}");
                steps[index].From = from;
                break;
            default:
                var last = steps[(index + 1) % steps.Count];
                names.Add($"exchange {steps[index].From} and {steps[index].To} with {last.From} and {last.To}");
                (steps[index].To, last.To) = (last.To, steps[index].To);
                break;
        }
    }

    private static void ChangeMembers(RandomEdits random, Plan plan, List<string> names, int amount, int place)
    {
        var members = plan.Members;
        var index = members.Count == 0 ? -1 : place % members.Count;
        switch (index < 0 ? 0 : random.Next(7))
        {
            case 0 or 1:
                var added = new Member(plan.Notifies) { Id = plan.NewId(), Name = $"member {amount}", Parent = (index < 0) || (amount % 3 == 0) ? null : members[index].Id };
                names.Add($"insert the resource {added.Id} under {added.Parent} at {index + 1}");
                members.Insert(index + 1, added);
                break;
            case 2:
                names.Add($"remove the resource {members[index].Id}");
                members.RemoveAt(index);
                break;
            case 3:
                names.Add($"replace the resource {members[index].Id}");
                members[index] = members[index].Copy(x => x.Name = $"copy {amount}");
                break;
            case 4:
                names.Add($"name of the resource {members[index].Id}");
                members[index].Name = $"name {amount}";
                break;
            case 5:
                var parent = amount % 2 == 0 ? null : members[amount % members.Count].Id;
                names.Add($"parent of the resource {members[index].Id}: {parent}");
                members[index].Parent = parent;
                break;
            default:
                var id = plan.NewId();
                names.Add($"ID of the resource {members[index].Id}: {id}");
                members[index].Id = id;
                break;
        }
    }

    private static void ChangeDuties(RandomEdits random, Plan plan, List<string> names, int amount, int place)
    {
        var duties = plan.Duties;
        if (plan.Members.Count == 0)
        {
            return;
        }

        var job = random.Pick(plan.Jobs.ToList()).Id;
        var member = random.Pick(plan.Members.ToList()).Id;
        var index = duties.Count == 0 ? -1 : place % duties.Count;
        switch (index < 0 ? 0 : random.Next(9))
        {
            case 0 or 1 or 2:
                names.Add($"assign {member} to {job} at {index + 1}");
                duties.Insert(index + 1, new Duty(plan.Notifies) { JobId = job, MemberId = member, Units = 50 + (amount % 50) });
                break;
            case 3:
                names.Add($"unassign {duties[index].MemberId} from {duties[index].JobId}");
                duties.RemoveAt(index);
                break;
            case 4:
                names.Add($"move the assignment from {index} to {amount % duties.Count}");
                Move(duties, index, amount % duties.Count);
                break;
            case 5:
                names.Add($"replace the assignment of {duties[index].MemberId} to {duties[index].JobId}");
                duties[index] = new Duty(plan.Notifies) { JobId = duties[index].JobId, MemberId = duties[index].MemberId, Units = 100 };
                break;
            case 6:
                names.Add($"units of {duties[index].MemberId} in {duties[index].JobId}");
                duties[index].Units = 50 + (amount % 50);
                break;
            case 7:
                names.Add($"assignment of {duties[index].MemberId} from {duties[index].JobId} to {job}");
                duties[index].JobId = job;
                break;
            default:
                names.Add($"assignment of {duties[index].JobId} from {duties[index].MemberId} to {member}");
                duties[index].MemberId = member;
                break;
        }
    }

    private static void Move<T>(IList<T> list, int from, int to)
    {
        if (list is ObservableCollection<T> observable)
        {
            observable.Move(from, to);
            return;
        }

        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
    }

    private static void Restore(Gantt gantt, GanttBinding<Plan> binding, Plan plan, Saved saved)
    {
        using (gantt.BeginUpdate())
        {
            plan.Restore(saved);
            if (!plan.Notifies)
            {
                binding.Refresh();
            }
        }
    }

    private static void AssertMatch(Gantt gantt, Plan plan, string context)
    {
        var snapshot = gantt.Snapshot;
        SnapshotAssert.SameLines(snapshot.Tasks.Select(Describe).Order(StringComparer.Ordinal), plan.Jobs.Select(Describe).Order(StringComparer.Ordinal), context);
        SnapshotAssert.SameLines(snapshot.Dependencies.Select(Describe).Order(StringComparer.Ordinal), plan.Steps.Select(Describe).Order(StringComparer.Ordinal), context);
        SnapshotAssert.SameLines(snapshot.Resources.Select(Describe).Order(StringComparer.Ordinal), plan.Members.Select(Describe).Order(StringComparer.Ordinal), context);
        foreach (var siblings in snapshot.Tasks.Select(static x => x.Id).Prepend(null).Select(x => x is null ? snapshot.TopLevel : snapshot.GetChildren(x)).Where(static x => !x.IsEmpty))
        {
            SnapshotAssert.SameLines(siblings.Select(static x => x.Id), plan.Jobs.Where(x => x.Parent == siblings[0].ParentId).OrderBy(x => plan.Ordered ? x.Order : 0).Select(static x => x.Id!), context);
        }

        foreach (var task in snapshot.Tasks)
        {
            SnapshotAssert.SameLines(task.Assignments.Select(static x => $"{x.ResourceId} {x.Units}"), plan.Duties.Where(x => x.JobId == task.Id).Select(static x => $"{x.MemberId} {x.Units}"), $"{context}, {task.Id}");
        }

        Assert.Equal(snapshot.Tasks.Sum(static x => x.Assignments.Length), plan.Duties.Count);
        Assert.All(plan.Items, static x => Assert.Equal(1, x.Listeners));
        SnapshotAssert.IndexMatches(snapshot, context);
    }

    private static void AssertReadAgain(Gantt gantt, Plan plan, string context)
    {
        var again = new Gantt();
        again.SetCalendars(gantt.Snapshot.Calendars, gantt.Snapshot.Calendar.Id);
        plan.Copy().Bind(again);
        SnapshotAssert.SameLines(again.Snapshot.Tasks.Select(static x => $"{x.Id} under {x.ParentId}: {String.Join(", ", x.Assignments)}"), gantt.Snapshot.Tasks.Select(static x => $"{x.Id} under {x.ParentId}: {String.Join(", ", x.Assignments)}"), context);
        SnapshotAssert.SameLines(again.Snapshot.Dependencies.Select(Describe).Order(StringComparer.Ordinal), gantt.Snapshot.Dependencies.Select(Describe).Order(StringComparer.Ordinal), context);
        SnapshotAssert.SameLines(again.Snapshot.Resources.Select(Describe).Order(StringComparer.Ordinal), gantt.Snapshot.Resources.Select(Describe).Order(StringComparer.Ordinal), context);
    }

    private static string Describe(GanttTask x) =>
        $"{x.Id} under {x.ParentId}: {x.Name} {x.Kind} {x.Mode} {x.Start:s} {x.Finish:s} {x.Progress} {x.Deadline:s} {x.Constraint} {x.CalendarId} {x.IgnoreResourceCalendars} {x.Notes} {x.Color}";

    private static string Describe(Job x) =>
        $"{x.Id} under {x.Parent}: {x.Name} {x.Kind} {x.Mode} {x.Start:s} {x.Finish:s} {x.Progress} {x.Deadline:s} {((x.Limit is { } type) && (x.LimitDate is { } date) ? new GanttConstraint(type, date) : null)} {x.Calendar} {x.Ignores} {x.Notes} {x.Color}";

    private static string Describe(GanttDependency x) => $"{x.PredecessorId} to {x.SuccessorId}: {x.Type} {x.Lag}";

    private static string Describe(Step x) => $"{x.From} to {x.To}: {x.Type} {new GanttLag(x.Lag, x.Unit)}";

    private static string Describe(GanttResource x) => $"{x.Id} under {x.ParentId}: {x.Name} {x.CalendarId}";

    private static string Describe(Member x) => $"{x.Id} under {x.Parent}: {x.Name} {x.Calendar}";

    private sealed record Saved(Job[] Jobs, Job[] JobValues, Step[] Steps, Step[] StepValues, Member[] Members, Member[] MemberValues, Duty[] Duties, Duty[] DutyValues);

    private sealed class Plan
    {
        private int created;

        public Plan(bool notifies, bool ordered, GanttSnapshot source)
            : this(notifies, ordered)
        {
            foreach (var task in source.Tasks)
            {
                var siblings = task.ParentId is { } parentId ? source.GetChildren(parentId) : source.TopLevel;
                Jobs.Add(new Job(notifies)
                {
                    Id = task.Id,
                    Name = task.Name,
                    Kind = task.Kind,
                    Mode = task.Mode,
                    Start = task.Start,
                    Finish = task.Finish,
                    Progress = task.Progress,
                    Parent = task.ParentId,
                    Order = siblings.IndexOf(task),
                    Calendar = task.CalendarId
                });
                foreach (var assignment in task.Assignments)
                {
                    Duties.Add(new Duty(notifies) { JobId = task.Id, MemberId = assignment.ResourceId, Units = assignment.Units });
                }
            }

            foreach (var dependency in source.Dependencies)
            {
                Steps.Add(new Step(notifies) { From = dependency.PredecessorId, To = dependency.SuccessorId, Type = dependency.Type, Lag = dependency.Lag.Value, Unit = dependency.Lag.Unit });
            }

            foreach (var resource in source.Resources)
            {
                Members.Add(new Member(notifies) { Id = resource.Id, Name = resource.Name, Parent = resource.ParentId, Calendar = resource.CalendarId });
            }
        }

        private Plan(bool notifies, bool ordered)
        {
            Notifies = notifies;
            Ordered = ordered;
            Jobs = New<Job>([]);
            Steps = New<Step>([]);
            Members = New<Member>([]);
            Duties = New<Duty>([]);
        }

        public bool Notifies { get; }

        public bool Ordered { get; }

        public IList<Job> Jobs { get; private set; }

        public IList<Step> Steps { get; private set; }

        public IList<Member> Members { get; private set; }

        public IList<Duty> Duties { get; private set; }

        public IEnumerable<Notifier> Items => Jobs.Concat<Notifier>(Steps).Concat(Members).Concat(Duties);

        public GanttBinding<Plan> Bind(Gantt gantt) =>
            gantt.Bind(this, b => b
                .Resources(static x => x.Members, r =>
                {
                    r.Create = () => new Member(Notifies);
                    r.Id(static x => x.Id).Name(static x => x.Name).Parent(static x => x.Parent).Calendar(static x => x.Calendar);
                })
                .Tasks(static x => x.Jobs, t =>
                {
                    t.Create = () => new Job(Notifies);
                    t.Id(static x => x.Id).Name(static x => x.Name).Kind(static x => x.Kind).Mode(static x => x.Mode).Start(static x => x.Start).Finish(static x => x.Finish).Progress(static x => x.Progress)
                        .Parent(static x => x.Parent).Calendar(static x => x.Calendar).IgnoreResourceCalendars(static x => x.Ignores).Deadline(static x => x.Deadline).Constraint(static x => x.Limit, static x => x.LimitDate)
                        .Notes(static x => x.Notes).Color(static x => x.Color);
                    if (Ordered)
                    {
                        t.Order(static x => x.Order);
                    }
                })
                .Assignments(static x => x.Duties, a =>
                {
                    a.Create = () => new Duty(Notifies);
                    a.Task(static x => x.JobId).Resource(static x => x.MemberId).Units(static x => x.Units);
                })
                .Dependencies(static x => x.Steps, d =>
                {
                    d.Create = () => new Step(Notifies);
                    d.Predecessor(static x => x.From).Successor(static x => x.To).Type(static x => x.Type).Lag(static x => x.Lag).LagUnit(static x => x.Unit);
                }));

        public string NewId() => $"n{created++}";

        public Job NewJob(string? parent, int day) =>
            new(Notifies) { Id = NewId(), Name = $"new {day}", Start = Monday.AddDays(day), Finish = Monday.AddDays(day + (day % 3)).AddHours(9), Parent = parent, Order = day % 5 };

        public Plan Copy()
        {
            var result = new Plan(false, Ordered);
            result.Replace(Save(), static x => x.Copy(), static x => x.Copy(), static x => x.Copy(), static x => x.Copy());
            return result;
        }

        public Saved Save() =>
            new(
                [.. Jobs],
                [.. Jobs.Select(static x => x.Copy())],
                [.. Steps],
                [.. Steps.Select(static x => x.Copy())],
                [.. Members],
                [.. Members.Select(static x => x.Copy())],
                [.. Duties],
                [.. Duties.Select(static x => x.Copy())]);

        public void Restore(Saved saved)
        {
            Restore(Members, saved.Members, saved.MemberValues, static (x, y) => x.Take(y));
            Restore(Jobs, saved.Jobs, saved.JobValues, static (x, y) => x.Take(y));
            Restore(Steps, saved.Steps, saved.StepValues, static (x, y) => x.Take(y));
            Restore(Duties, saved.Duties, saved.DutyValues, static (x, y) => x.Take(y));
        }

        public void Replace(Saved saved)
        {
            Restore(saved);
            Replace(saved, static x => x, static x => x, static x => x, static x => x);
        }

        private static void Restore<T>(IList<T> list, T[] items, T[] values, Action<T, T> take)
            where T : class
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (!items.Contains(list[i]))
                {
                    list.RemoveAt(i);
                }
            }

            for (var i = 0; i < items.Length; i++)
            {
                take(items[i], values[i]);
                var index = list.IndexOf(items[i]);
                if (index < 0)
                {
                    list.Insert(i, items[i]);
                }
                else if (index != i)
                {
                    Move(list, index, i);
                }
            }
        }

        private void Replace(Saved saved, Func<Job, Job> job, Func<Step, Step> step, Func<Member, Member> member, Func<Duty, Duty> duty)
        {
            Jobs = New(saved.Jobs.Select(job));
            Steps = New(saved.Steps.Select(step));
            Members = New(saved.Members.Select(member));
            Duties = New(saved.Duties.Select(duty));
        }

        private IList<T> New<T>(IEnumerable<T> items) => Notifies ? new ObservableCollection<T>(items) : new List<T>(items);
    }

    private sealed class Job(bool notifies) : Notifier(notifies)
    {
        public string? Id { get; set => Set(ref field, value); }

        public string Name { get; set => Set(ref field, value); } = string.Empty;

        public GanttTaskKind Kind { get; set => Set(ref field, value); }

        public GanttTaskMode Mode { get; set => Set(ref field, value); }

        public DateTime Start { get; set => Set(ref field, value); }

        public DateTime Finish { get; set => Set(ref field, value); }

        public int Progress { get; set => Set(ref field, value); }

        public string? Parent { get; set => Set(ref field, value); }

        public int Order { get; set => Set(ref field, value); }

        public string? Calendar { get; set => Set(ref field, value); }

        public bool Ignores { get; set => Set(ref field, value); }

        public DateTime? Deadline { get; set => Set(ref field, value); }

        public GanttConstraintType? Limit { get; set => Set(ref field, value); }

        public DateTime? LimitDate { get; set => Set(ref field, value); }

        public string? Notes { get; set => Set(ref field, value); }

        public string? Color { get; set => Set(ref field, value); }

        public Job Copy(Action<Job>? change = null)
        {
            var result = new Job(Notifies);
            result.Take(this);
            change?.Invoke(result);
            return result;
        }

        public void Take(Job other) =>
            (Id, Name, Kind, Mode, Start, Finish, Progress, Parent, Order, Calendar, Ignores, Deadline, Limit, LimitDate, Notes, Color) =
            (other.Id, other.Name, other.Kind, other.Mode, other.Start, other.Finish, other.Progress, other.Parent, other.Order, other.Calendar, other.Ignores, other.Deadline, other.Limit, other.LimitDate, other.Notes, other.Color);
    }

    private sealed class Step(bool notifies) : Notifier(notifies)
    {
        public string? From { get; set => Set(ref field, value); }

        public string? To { get; set => Set(ref field, value); }

        public GanttDependencyType Type { get; set => Set(ref field, value); }

        public double Lag { get; set => Set(ref field, value); }

        public GanttLagUnit Unit { get; set => Set(ref field, value); }

        public Step Copy()
        {
            var result = new Step(Notifies);
            result.Take(this);
            return result;
        }

        public void Take(Step other) => (From, To, Type, Lag, Unit) = (other.From, other.To, other.Type, other.Lag, other.Unit);
    }

    private sealed class Member(bool notifies) : Notifier(notifies)
    {
        public string? Id { get; set => Set(ref field, value); }

        public string Name { get; set => Set(ref field, value); } = string.Empty;

        public string? Parent { get; set => Set(ref field, value); }

        public string? Calendar { get; set => Set(ref field, value); }

        public Member Copy(Action<Member>? change = null)
        {
            var result = new Member(Notifies);
            result.Take(this);
            change?.Invoke(result);
            return result;
        }

        public void Take(Member other) => (Id, Name, Parent, Calendar) = (other.Id, other.Name, other.Parent, other.Calendar);
    }

    private sealed class Duty(bool notifies) : Notifier(notifies)
    {
        public string? JobId { get; set => Set(ref field, value); }

        public string? MemberId { get; set => Set(ref field, value); }

        public int Units { get; set => Set(ref field, value); } = 100;

        public Duty Copy()
        {
            var result = new Duty(Notifies);
            result.Take(this);
            return result;
        }

        public void Take(Duty other) => (JobId, MemberId, Units) = (other.JobId, other.MemberId, other.Units);
    }

    private abstract class Notifier(bool notifies) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool Notifies { get; } = notifies;

        public int Listeners => PropertyChanged?.GetInvocationList().Length ?? 0;

        protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (!EqualityComparer<T>.Default.Equals(field, value))
            {
                field = value;
                if (Notifies)
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
                }
            }
        }
    }
}
