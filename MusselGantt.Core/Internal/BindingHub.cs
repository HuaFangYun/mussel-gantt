namespace MusselGantt.Internal;

internal sealed record BindingRefusal(GanttReason Reason, string Message)
{
    public static BindingRefusal ReadOnly(string what) => new(new GanttReason(GanttReasonKind.NotAllowed), $"The list of the {what} cannot add or remove items.");

    public static BindingRefusal Id(string id, string property) => new(new GanttReason(GanttReasonKind.NotAllowed), $"The ID '{id}' cannot be written to the property '{property}'.");
}

internal interface IBindingSide
{
    IBoundItems Items { get; }

    BindingRefusal? Check(IElementReader before, IElementReader after, ChangeSet changes);

    BindingRefusal? CheckTaskId(string taskId);

    BindingRefusal? CheckResourceId(string resourceId);

    void Rebind(GanttSnapshot snapshot);

    void Write(GanttChangedEventArgs e);

    void RenameTask(GanttIdChange change, GanttSnapshot after);

    void RenameResource(GanttIdChange change, GanttSnapshot after);

    void ApplyRenames();

    void Apply(SnapshotEditor editor);

    void EndApply(bool applied);

    void Detach();
}

internal interface ITaskSide : IBindingSide
{
    List<GanttTask> Read(GanttSnapshot current);

    string NewId();
}

internal interface IResourceSide : IBindingSide
{
    List<GanttResource> Read(GanttSnapshot current);

    string NewId();
}

internal interface IDependencySide : IBindingSide
{
    List<GanttDependency> Read();
}

internal interface IAssignmentSide : IBindingSide
{
    Dictionary<string, List<GanttAssignment>> Read(GanttSnapshot current);
}

internal sealed class BindingHub(Gantt gantt)
{
    private static readonly GanttWriteOptions Intake = new() { History = GanttHistoryMode.Skip };

    private int writing;

    private bool syncing;

    private bool again;

    private bool reloadPending;

    private bool taking;

    public Gantt Gantt { get; } = gantt;

    public ITaskSide? Tasks { get; set; }

    public IResourceSide? Resources { get; set; }

    public IDependencySide? Dependencies { get; set; }

    public IAssignmentSide? Assignments { get; set; }

    public bool IsWriting => writing > 0;

    public bool CanChangeTasks => Tasks?.Items.CanChange ?? true;

    public bool CanChangeDependencies => Dependencies?.Items.CanChange ?? true;

    private IEnumerable<IBindingSide> Sides
    {
        get
        {
            if (Resources is not null)
            {
                yield return Resources;
            }

            if (Tasks is not null)
            {
                yield return Tasks;
            }

            if (Dependencies is not null)
            {
                yield return Dependencies;
            }

            if (Assignments is not null)
            {
                yield return Assignments;
            }
        }
    }

    public string NewTaskId() => Tasks?.NewId() ?? GanttIds.Create();

    public string NewResourceId() => Resources?.NewId() ?? GanttIds.Create();

    public BindingRefusal? Check(IElementReader before, IElementReader after, ChangeSet changes) =>
        taking ? null : Sides.Select(x => x.Check(before, after, changes)).FirstOrDefault(static x => x is not null);

    public BindingRefusal? CheckTaskId(string id) => Sides.Select(x => x.CheckTaskId(id)).FirstOrDefault(static x => x is not null);

    public BindingRefusal? CheckResourceId(string id) => Sides.Select(x => x.CheckResourceId(id)).FirstOrDefault(static x => x is not null);

    public void Write(GanttChangedEventArgs e)
    {
        taking = false;
        writing++;
        try
        {
            foreach (var side in Sides)
            {
                if (e.IsReset)
                {
                    side.Rebind(e.After);
                    continue;
                }

                foreach (var change in e.RenamedResources)
                {
                    side.RenameResource(change, e.After);
                }

                foreach (var change in e.RenamedTasks)
                {
                    side.RenameTask(change, e.After);
                }

                side.Write(e);
            }
        }
        finally
        {
            writing--;
        }
    }

    public void Run(Action action)
    {
        writing++;
        try
        {
            action();
        }
        finally
        {
            writing--;
        }
    }

    public void Refresh()
    {
        if (Sides.Any(static x => x.Items.IsReplaced))
        {
            reloadPending = true;
        }
        else
        {
            foreach (var side in Sides)
            {
                side.Items.MarkAll();
            }
        }

        Sync();
    }

    public void RequestReload()
    {
        reloadPending = true;
        Sync();
    }

    public void OnSourceChanged(string? propertyName)
    {
        if (IsWriting)
        {
            return;
        }

        if (Sides.Any(x => x.Items.IsReplaced && (String.IsNullOrEmpty(propertyName) || String.Equals(x.Items.ListName, propertyName, StringComparison.Ordinal))))
        {
            RequestReload();
        }
    }

    public void Sync()
    {
        if (Gantt.IsUpdating)
        {
            return;
        }

        if (syncing)
        {
            again = true;
            return;
        }

        syncing = true;
        try
        {
            do
            {
                again = false;
                if (reloadPending)
                {
                    reloadPending = false;
                    Reload();
                }
                else if (Sides.Any(static x => x.Items.IsDirty))
                {
                    Take();
                }
            }
            while (again);
        }
        finally
        {
            syncing = false;
            again = false;
        }
    }

    public void Reload()
    {
        var current = Gantt.Snapshot;
        var editor = new SnapshotEditor(GanttSnapshot.Empty, Gantt.DataType);
        editor.SetCalendars(current.Calendars, current.Calendar.Id);
        editor.SetStatusDate(current.StatusDate);
        var resources = Resources?.Read(current) ?? [.. current.Resources];
        foreach (var resource in resources)
        {
            editor.AddResource(resource with { ParentId = null }, null);
        }

        editor.ReplaceResources([.. resources.Where(static x => x.ParentId is not null)]);

        var assignments = Assignments?.Read(current);
        foreach (var task in Tasks?.Read(current) ?? [.. current.Tasks])
        {
            var assigned = assignments is not null
                ? assignments.GetValueOrDefault(task.Id) ?? []
                : task.Assignments.Where(x => editor.HasResource(x.ResourceId));
            editor.AddTask(task with { Assignments = [.. assigned] }, null);
        }

        if (assignments?.Keys.FirstOrDefault(x => editor.Find(x) is null) is { } missing)
        {
            throw new GanttException($"The task '{missing}' does not exist.");
        }

        foreach (var dependency in Dependencies?.Read() ?? [.. current.Dependencies.Where(x => (editor.Find(x.PredecessorId) is not null) && (editor.Find(x.SuccessorId) is not null))])
        {
            editor.AddDependency(dependency);
        }

        editor.Complete();
        Gantt.Reload(editor.Build(current.Version + 1));
    }

    public void Detach()
    {
        foreach (var side in Sides)
        {
            side.Detach();
        }
    }

    private void Take()
    {
        var applied = false;
        try
        {
            foreach (var side in Sides)
            {
                side.ApplyRenames();
            }

            taking = true;
            Gantt.Write(Intake, GanttChangeOrigin.Api, editor =>
            {
                foreach (var side in Sides)
                {
                    side.Apply(editor);
                }
            });
            applied = true;
        }
        finally
        {
            taking = false;
            foreach (var side in Sides)
            {
                if (!applied)
                {
                    side.Items.Drop();
                }

                side.EndApply(applied);
            }
        }
    }
}
