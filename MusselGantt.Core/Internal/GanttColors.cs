namespace MusselGantt.Internal;

using System.Collections.Immutable;

internal readonly record struct ColorOptions(GanttColorMode Mode, int AutoLevel, int PaletteSize);

internal sealed class GanttColors(GanttSnapshot snapshot, ColorOptions options)
{
    private static readonly GanttTaskColor TaskDefault = new(GanttColorKind.TaskDefault);

    private static readonly GanttTaskColor GroupDefault = new(GanttColorKind.GroupDefault);

    private Dictionary<int, int>? numbers;

    private ImmutableDictionary<string, GanttTaskColor>? resources;

    public ImmutableDictionary<string, GanttTaskColor> Resources => resources ??= ResourceColors(snapshot, options.PaletteSize);

    private TaskTable Tasks => snapshot.Index.Tasks;

    public static ImmutableDictionary<string, GanttTaskColor> ResourceColors(GanttSnapshot snapshot, int paletteSize)
    {
        var size = Math.Max(1, paletteSize);
        var builder = ImmutableDictionary.CreateBuilder<string, GanttTaskColor>(StringComparer.Ordinal);
        var next = 0;
        foreach (var resource in snapshot.Resources)
        {
            builder[resource.Id] = resource.Color is { } color
                ? new GanttTaskColor(GanttColorKind.Color, color)
                : new GanttTaskColor(GanttColorKind.Palette, null, next++ % size);
        }

        return builder.ToImmutable();
    }

    public GanttTaskColor At(int row) => Of(snapshot.Index.Rows.SlotAt(row));

    public ImmutableDictionary<string, GanttTaskColor> ToDictionary()
    {
        var builder = ImmutableDictionary.CreateBuilder<string, GanttTaskColor>(StringComparer.Ordinal);
        for (var row = 0; row < snapshot.Tasks.Length; row++)
        {
            builder[snapshot.Tasks[row].Id] = At(row);
        }

        return builder.ToImmutable();
    }

    public GanttColors After(GanttSnapshot next, ColorOptions value, IReadOnlyList<int>? differing)
    {
        if ((options != value) || (differing is null))
        {
            return new GanttColors(next, value);
        }

        var tasks = next.Index.Tasks;
        return new GanttColors(next, value)
        {
            numbers = differing.All(x => SameNumber(Tasks.At(x), tasks.At(x))) ? numbers : null,
            resources = next.Resources == snapshot.Resources ? resources : null
        };
    }

    public bool IsFor(GanttSnapshot current, ColorOptions value) => ReferenceEquals(snapshot, current) && (options == value);

    private GanttTaskColor Of(int slot)
    {
        var node = Tasks[slot];
        if (options.Mode == GanttColorMode.Resource)
        {
            return node switch
            {
                { Task.Color: { } color } => new GanttTaskColor(GanttColorKind.Color, color),
                { IsGroup: true } => GroupDefault,
                { Task.Assignments: [var first, ..] } when Resources.TryGetValue(first.ResourceId, out var resourceColor) => resourceColor,
                _ => TaskDefault
            };
        }

        for (var current = slot; current != TaskTable.Root; current = Tasks[current].Parent)
        {
            if (Tasks[current].Task.Color is { } color)
            {
                return new GanttTaskColor(GanttColorKind.Color, color);
            }

            if (IsNumbered(Tasks[current]))
            {
                return new GanttTaskColor(GanttColorKind.Palette, null, (numbers ??= Number())[current] % Math.Max(1, options.PaletteSize));
            }
        }

        return node.IsGroup ? GroupDefault : TaskDefault;
    }

    private bool IsNumbered(TaskNode node) =>
        (options.Mode == GanttColorMode.Group) && node.IsGroup && (node.Level == options.AutoLevel) && (node.Task.Color is null);

    private bool SameNumber(TaskNode? before, TaskNode? after)
    {
        if ((before is null) || (after is null) || (before.Level != after.Level) || (before.Parent != after.Parent))
        {
            return Math.Min(before?.Level ?? Int32.MaxValue, after?.Level ?? Int32.MaxValue) > options.AutoLevel;
        }

        return before.Level < options.AutoLevel ? ReferenceEquals(before.Children, after.Children) : IsNumbered(before) == IsNumbered(after);
    }

    private Dictionary<int, int> Number()
    {
        var result = new Dictionary<int, int>();
        var stack = new Stack<int>([TaskTable.Root]);
        while (stack.TryPop(out var slot))
        {
            var node = Tasks[slot];
            if (IsNumbered(node))
            {
                result.Add(slot, result.Count);
            }

            for (var i = node.Children.Count - 1; (node.Level < options.AutoLevel) && (i >= 0); i--)
            {
                stack.Push(node.Children[i]);
            }
        }

        return result;
    }
}
