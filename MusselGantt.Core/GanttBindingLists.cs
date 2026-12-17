namespace MusselGantt;

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

using MusselGantt.Internal;

public sealed class GanttBindingLists<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
    where T : class
{
    private readonly BindingHub hub;

    private readonly T source;

    internal GanttBindingLists(BindingHub hub, T source)
    {
        this.hub = hub;
        this.source = source;
    }

    public GanttBindingLists<T> Tasks<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttTaskBinding<TItem>> fields)
        where TItem : class
    {
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttTaskBinding<TItem>(hub, bound.Name, () => bound.Get(source));
        fields(side);
        side.Validate();
        hub.Tasks = hub.Tasks is null ? side : throw Bound();
        return this;
    }

    public GanttBindingLists<T> Dependencies<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttDependencyBinding<TItem>> fields)
        where TItem : class
    {
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttDependencyBinding<TItem>(hub, bound.Name, () => bound.Get(source));
        fields(side);
        side.Validate();
        hub.Dependencies = hub.Dependencies is null ? side : throw Bound();
        return this;
    }

    public GanttBindingLists<T> Resources<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttResourceBinding<TItem>> fields)
        where TItem : class
    {
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttResourceBinding<TItem>(hub, bound.Name, () => bound.Get(source));
        fields(side);
        side.Validate();
        hub.Resources = hub.Resources is null ? side : throw Bound();
        return this;
    }

    public GanttBindingLists<T> Assignments<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.PublicProperties)] TItem>(Expression<Func<T, IList<TItem>>> list, Action<GanttAssignmentBinding<TItem>> fields)
        where TItem : class
    {
        var bound = BoundList<T, TItem>.Of(list);
        var side = new GanttAssignmentBinding<TItem>(hub, bound.Name, () => bound.Get(source));
        fields(side);
        side.Validate();
        hub.Assignments = hub.Assignments is null ? side : throw Bound();
        return this;
    }

    private static InvalidOperationException Bound() => new("The list is already bound.");
}
