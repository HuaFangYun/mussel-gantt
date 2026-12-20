namespace Example.Client.Components;

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

public sealed class WorkPlan
{
    public ObservableCollection<WorkItem> Items { get; } = [];

    public ObservableCollection<WorkLink> Links { get; } = [];

    public ObservableCollection<Worker> Workers { get; } = [];

    public ObservableCollection<WorkAssignment> Assignments { get; } = [];

    public static WorkPlan Create(DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7);
        var plan = new WorkPlan();
        plan.Workers.Add(new Worker { Id = 1, Name = "青木" });
        plan.Workers.Add(new Worker { Id = 2, Name = "佐藤" });
        plan.Workers.Add(new Worker { Id = 3, Name = "鈴木" });
        plan.Add(1, "準備", null, 0, monday, monday.AddDays(10), 0);
        plan.Add(2, "要件整理", 1, 0, monday, monday.AddDays(4), 100, 1);
        plan.Add(3, "画面設計", 1, 1, monday.AddDays(7), monday.AddDays(10), 50, 2);
        plan.Add(4, "作成", null, 1, monday.AddDays(11), monday.AddDays(18), 0);
        plan.Add(5, "画面作成", 4, 0, monday.AddDays(11), monday.AddDays(18), 0, 2);
        plan.Add(6, "API 作成", 4, 1, monday.AddDays(11), monday.AddDays(17), 0, 3);
        plan.Add(7, "確認", null, 2, monday.AddDays(21), monday.AddDays(23), 0, 1);
        plan.Links.Add(new WorkLink { From = 2, To = 3 });
        plan.Links.Add(new WorkLink { From = 3, To = 5 });
        plan.Links.Add(new WorkLink { From = 3, To = 6 });
        plan.Links.Add(new WorkLink { From = 5, To = 7 });
        plan.Links.Add(new WorkLink { From = 6, To = 7 });
        return plan;
    }

    private void Add(int id, string title, int? parentId, int order, DateOnly begin, DateOnly end, int progress, int? workerId = null)
    {
        Items.Add(new WorkItem { Id = id, Title = title, ParentId = parentId, Order = order, Begin = begin.ToDateTime(new TimeOnly(8, 0)), End = end.ToDateTime(new TimeOnly(17, 0)), Progress = progress });
        if (workerId is { } worker)
        {
            Assignments.Add(new WorkAssignment { ItemId = id, WorkerId = worker });
        }
    }
}

public abstract class WorkObject : INotifyPropertyChanged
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

public sealed class WorkItem : WorkObject
{
    public int Id { get; set => Set(ref field, value); }

    public string Title { get; set => Set(ref field, value); } = string.Empty;

    public DateTime Begin { get; set => Set(ref field, value); }

    public DateTime End { get; set => Set(ref field, value); }

    public int? ParentId { get; set => Set(ref field, value); }

    public int Order { get; set => Set(ref field, value); }

    public int Progress { get; set => Set(ref field, value); }
}

public sealed class Worker : WorkObject
{
    public int Id { get; set => Set(ref field, value); }

    public string Name { get; set => Set(ref field, value); } = string.Empty;
}

public sealed class WorkLink
{
    public int From { get; set; }

    public int To { get; set; }
}

public sealed class WorkAssignment
{
    public int ItemId { get; set; }

    public int WorkerId { get; set; }
}
