namespace MusselGantt.Internal;

internal sealed class NodeList<T>
{
    private readonly object? owner;

    private T[] items;

    private NodeList(object? owner, T[] items, int count)
    {
        this.owner = owner;
        this.items = items;
        Count = count;
    }

    public static NodeList<T> Empty { get; } = new(null, [], 0);

    public int Count { get; private set; }

    public ReadOnlySpan<T> Items => items.AsSpan(0, Count);

    public T this[int index]
    {
        get => items[index];
        set => items[index] = value;
    }

    public NodeList<T> For(object token)
    {
        if (ReferenceEquals(owner, token))
        {
            return this;
        }

        var copy = new T[Count + 1];
        Items.CopyTo(copy);
        return new NodeList<T>(token, copy, Count);
    }

    public void Insert(int index, T item)
    {
        if (Count == items.Length)
        {
            Array.Resize(ref items, Math.Max(4, Count * 2));
        }

        Array.Copy(items, index, items, index + 1, Count - index);
        items[index] = item;
        Count++;
    }

    public void RemoveAt(int index)
    {
        Count--;
        Array.Copy(items, index + 1, items, index, Count - index);
        items[Count] = default!;
    }
}
