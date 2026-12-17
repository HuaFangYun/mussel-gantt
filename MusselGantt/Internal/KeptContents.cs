namespace MusselGantt.Internal;

using System.Diagnostics.CodeAnalysis;

internal readonly record struct TaskInputs(TaskNode Node, RowTable? Rows, GanttTaskColor Color, GanttTaskPermissions Permissions, string? Classes, string? Tooltip, CriticalState Critical);

internal readonly record struct LineInputs(TaskNode From, TaskNode To, int FromTop, int ToTop, bool Critical);

internal sealed class KeptContents<TKey, TInputs, TContent>(IEqualityComparer<TKey>? comparer = null)
    where TKey : notnull
    where TInputs : struct, IEquatable<TInputs>
    where TContent : class
{
    private Dictionary<TKey, (TInputs Inputs, TContent Content)> items = new(comparer);

    private Dictionary<TKey, (TInputs Inputs, TContent Content)> previous = new(comparer);

    private object? version;

    private object? options;

    private bool keeps;

    public bool Begin(object nextVersion, object nextOptions)
    {
        var sameOptions = Equals(options, nextOptions);
        if (sameOptions && ReferenceEquals(version, nextVersion))
        {
            return false;
        }

        version = nextVersion;
        options = nextOptions;
        keeps = sameOptions && (keeps || (items.Count > 0));
        if (items.Count > 0)
        {
            (items, previous) = (previous, items);
            items.Clear();
        }

        return true;
    }

    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TContent content)
    {
        var found = items.TryGetValue(key, out var item);
        content = item.Content;
        return found;
    }

    public bool TryKeep(TKey key, TInputs inputs, [MaybeNullWhen(false)] out TContent content)
    {
        var found = previous.TryGetValue(key, out var item) && keeps && item.Inputs.Equals(inputs);
        content = item.Content;
        if (found)
        {
            items[key] = item;
        }

        return found;
    }

    public TContent Add(TKey key, TInputs inputs, TContent content)
    {
        var kept = previous.TryGetValue(key, out var item) && item.Content.Equals(content) ? item.Content : content;
        items[key] = (inputs, kept);
        return kept;
    }
}
