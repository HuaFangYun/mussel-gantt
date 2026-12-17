namespace MusselGantt.Internal;

internal sealed class TaskPlaces<TItem>
    where TItem : class
{
    private readonly GanttSnapshot snapshot;

    private readonly BoundItems<TItem, string> bound;

    private readonly Dictionary<string, TItem> items;

    private readonly GanttTask[] moving;

    private readonly Dictionary<string, string?> following = new(StringComparer.Ordinal);

    private readonly Dictionary<int, int> movingChildren = [];

    private readonly HashSet<string> inserted = new(StringComparer.Ordinal);

    public TaskPlaces(GanttSnapshot snapshot, BoundItems<TItem, string> bound, Dictionary<string, TItem> items, IEnumerable<string> taskIds)
    {
        this.snapshot = snapshot;
        this.bound = bound;
        this.items = items;
        moving = [.. taskIds.Select(snapshot.Find).OfType<GanttTask>().OrderBy(x => snapshot.RowOf(x.Id))];
        foreach (var task in moving)
        {
            following[task.Id] = null;
            var parent = snapshot.ParentAt(snapshot.RowOf(task.Id));
            movingChildren[parent] = movingChildren.GetValueOrDefault(parent) + 1;
        }

        for (var i = moving.Length - 1; i >= 0; i--)
        {
            following[moving[i].Id] = NextOf(moving[i]);
        }
    }

    public void Insert(GanttTask task, TItem item)
    {
        bound.Insert(RoomFor(task).Target, item);
        inserted.Add(task.Id);
    }

    public void Arrange(Func<string, bool> isUnderNewParent)
    {
        foreach (var task in moving)
        {
            var position = PositionOf(task.Id);
            var (low, high, target) = RoomFor(task);
            if ((position < 0) || (position == target) || ((position > low) && (position < high) && !inserted.Contains(task.Id) && !isUnderNewParent(task.Id)))
            {
                continue;
            }

            var block = BlockOf(snapshot.RowOf(task.Id), position);
            var start = target - block.Count(x => x < target);
            if (start != position)
            {
                Move(block, start);
            }
        }
    }

    private int PositionOf(string taskId) => items.TryGetValue(taskId, out var item) ? bound.IndexOf(item) : -1;

    private string? NextOf(GanttTask task)
    {
        var row = snapshot.RowOf(task.Id);
        for (var i = snapshot.PositionAt(row) + 1; i <= snapshot.SiblingCountAt(row); i++)
        {
            var id = snapshot.Tasks[snapshot.SiblingRowAt(row, i)].Id;
            if (following.TryGetValue(id, out var next))
            {
                return next;
            }

            if (PositionOf(id) >= 0)
            {
                return id;
            }
        }

        return null;
    }

    private (int Low, int High, int Target) RoomFor(GanttTask task)
    {
        var row = snapshot.RowOf(task.Id);
        var next = following.GetValueOrDefault(task.Id) is { } nextId ? PositionOf(nextId) : -1;
        for (var i = snapshot.PositionAt(row) - 1; i > 0; i--)
        {
            var previous = snapshot.SiblingRowAt(row, i);
            var low = PositionOf(snapshot.Tasks[previous].Id);
            if (low >= 0)
            {
                var high = next > low ? next : bound.Count;
                return (low, high, Math.Min(Math.Max(low, EndOf(previous)) + 1, high));
            }
        }

        var first = next < 0 ? bound.Count : next;
        var under = task.ParentId is { } parentId ? PositionOf(parentId) : -1;
        return (-1, first, under < 0 ? first : Math.Min(under + 1, first));
    }

    private int EndOf(int row)
    {
        for (var last = row + snapshot.SizeAt(row) - 1; last > row; last--)
        {
            var position = PositionOf(snapshot.Tasks[last].Id);
            if (position >= 0)
            {
                return position;
            }
        }

        return -1;
    }

    private List<int> BlockOf(int row, int position)
    {
        var last = row + snapshot.SizeAt(row) - 1;
        var result = new List<int> { position };
        var carried = new HashSet<int> { row };
        var missing = new Dictionary<int, int>();
        for (var i = position + 1; (i < bound.Count) && (result.Count <= last - row) && bound.TryGetKey(bound[i], out var id); i++)
        {
            var at = snapshot.RowOf(id);
            var root = MovingRootOf(at);
            if (root < 0)
            {
                break;
            }

            if (carried.Contains(root) || ((root == at) && (at > row) && (at <= last)))
            {
                result.Add(i);
                carried.Add(root);
                if (root != at)
                {
                    var parent = snapshot.ParentAt(at);
                    missing[parent] = missing.GetValueOrDefault(parent, snapshot.SiblingCountAt(at) - movingChildren.GetValueOrDefault(parent)) - 1;
                }
            }
        }

        return missing.Values.All(static x => x == 0) ? result : [position];
    }

    private int MovingRootOf(int row)
    {
        while ((row >= 0) && !following.ContainsKey(snapshot.Tasks[row].Id))
        {
            row = snapshot.ParentAt(row);
        }

        return row;
    }

    private void Move(List<int> block, int start)
    {
        var moved = block.Select(x => bound[x]).ToArray();
        for (var i = block.Count - 1; i >= 0; i--)
        {
            bound.RemoveAt(block[i]);
        }

        for (var i = 0; i < moved.Length; i++)
        {
            bound.Insert(start + i, moved[i]);
        }
    }
}
