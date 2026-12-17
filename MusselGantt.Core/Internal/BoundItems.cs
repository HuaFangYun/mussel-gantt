namespace MusselGantt.Internal;

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

internal interface IBoundItems
{
    string ListName { get; }

    bool IsReplaced { get; }

    bool CanChange { get; }

    bool IsDirty { get; }

    void MarkAll();

    void Drop();
}

internal sealed record ItemChanges<TItem>(List<TItem> Changed, List<TItem> Removed, List<TItem> Moved, List<(TItem Item, int Index)> Arrived);

internal sealed class BoundItems<TItem, TKey>(BindingHub hub, string listName, string what, Func<IList<TItem>?> source) : IBoundItems
    where TItem : class
    where TKey : notnull
{
    private readonly Dictionary<TItem, Entry> entries = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<TItem, int> touched = new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<TItem> dirty = new(ReferenceEqualityComparer.Instance);

    private (IList<TItem>? List, List<(TItem Item, TKey Key)> Items) loaded = (null, []);

    private IList<TItem>? list;

    private INotifyCollectionChanged? observed;

    private bool all;

    private bool stale;

    private bool editing;

    private int shift;

    public string ListName => listName;

    public bool IsReplaced => !ReferenceEquals(list, source());

    public bool CanChange => list is { IsReadOnly: false };

    public bool IsDirty => all || (touched.Count > 0) || (dirty.Count > 0);

    public HashSet<string> Names { get; } = new(StringComparer.Ordinal);

    public IList<TItem>? Source => source();

    public IReadOnlyCollection<TItem> Waiting => all ? entries.Keys : dirty;

    public int Count => list?.Count ?? 0;

    public TItem this[int index] => list![index];

    public bool IsWaiting(TItem item) => dirty.Contains(item);

    public bool Contains(TItem item) => entries.ContainsKey(item);

    public TKey KeyOf(TItem item) => entries[item].Key;

    public bool TryGetKey(TItem item, [MaybeNullWhen(false)] out TKey key)
    {
        var known = entries.TryGetValue(item, out var entry);
        key = known ? entry!.Key : default;
        return known;
    }

    public void Load(IList<TItem>? next, List<(TItem Item, TKey Key)> items) => loaded = (next, items);

    public List<(TItem Item, TKey Key)> Bind()
    {
        var (next, items) = loaded;
        Reset(next);
        for (var i = 0; i < items.Count; i++)
        {
            Track(items[i].Item, items[i].Key, i);
        }

        return items;
    }

    public void Detach() => Reset(null);

    public void Track(TItem item, TKey key, int? place = null)
    {
        if (entries.TryGetValue(item, out var entry))
        {
            entry.Key = key;
            entry.Place = place ?? entry.Place;
            return;
        }

        entries.Add(item, new Entry(key, place ?? -1));
        if (item is INotifyPropertyChanged notifier)
        {
            notifier.PropertyChanged += OnItemChanged;
        }
    }

    public void Forget(TItem item)
    {
        if (entries.Remove(item) && (item is INotifyPropertyChanged notifier))
        {
            notifier.PropertyChanged -= OnItemChanged;
        }

        dirty.Remove(item);
        touched.Remove(item);
    }

    public void MarkAll() => all = true;

    public ItemChanges<TItem>? Take()
    {
        if (!IsDirty)
        {
            return null;
        }

        var result = new ItemChanges<TItem>([], [], [], []);
        if (all || (stale && (touched.Count > 0)))
        {
            Scan(result);
        }
        else
        {
            foreach (var (item, place) in touched)
            {
                Classify(result, item, place);
            }
        }

        result.Arrived.Sort(static (x, y) => x.Index.CompareTo(y.Index));
        result.Changed.AddRange(Waiting.Where(x => entries[x].Place >= 0));
        all = false;
        touched.Clear();
        dirty.Clear();
        return result;
    }

    public List<TKey> TakeReplacements(ItemChanges<TItem> taken, Dictionary<TKey, TItem> items, Func<TItem, TKey?> read)
    {
        var gone = taken.Removed.Select(KeyOf).ToHashSet(items.Comparer);
        bool Replaces((TItem Item, int Index) arrived)
        {
            if ((read(arrived.Item) is not { } key) || !gone.Remove(key))
            {
                return false;
            }

            Forget(items[key]);
            items[key] = arrived.Item;
            Track(arrived.Item, key, arrived.Index);
            taken.Changed.Add(arrived.Item);
            taken.Moved.Add(arrived.Item);
            return true;
        }

        if (gone.Count > 0)
        {
            taken.Arrived.RemoveAll(Replaces);
        }

        return [.. gone];
    }

    public void Drop()
    {
        all = false;
        stale = true;
        touched.Clear();
        dirty.Clear();
    }

    public int IndexOf(TItem item)
    {
        if (!entries.TryGetValue(item, out var entry) || ((entry.Place < 0) && !stale))
        {
            return -1;
        }

        var index = Search(item, entry.Place);
        entry.Place = index < 0 ? entry.Place : index;
        return index;
    }

    public void Add(TItem item)
    {
        editing = true;
        list!.Add(item);
        editing = false;
        entries[item].Place = list.Count - 1;
    }

    public void Insert(int index, TItem item)
    {
        editing = true;
        list!.Insert(index, item);
        editing = false;
        entries[item].Place = index;
    }

    public void RemoveAt(int index)
    {
        editing = true;
        list!.RemoveAt(index);
        editing = false;
    }

    public void Remove(TItem item)
    {
        var index = CanChange ? IndexOf(item) : -1;
        Forget(item);
        if (index >= 0)
        {
            RemoveAt(index);
        }
    }

    private void Reset(IList<TItem>? next)
    {
        foreach (var notifier in entries.Keys.OfType<INotifyPropertyChanged>())
        {
            notifier.PropertyChanged -= OnItemChanged;
        }

        loaded = (null, []);
        entries.Clear();
        touched.Clear();
        dirty.Clear();
        all = false;
        stale = false;
        list = next;
        if (ReferenceEquals(observed, next))
        {
            return;
        }

        if (observed is not null)
        {
            observed.CollectionChanged -= OnListChanged;
        }

        observed = next as INotifyCollectionChanged;
        if (observed is not null)
        {
            observed.CollectionChanged += OnListChanged;
        }
    }

    private void Scan(ItemChanges<TItem> result)
    {
        var places = new Dictionary<TItem, int>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < Count; i++)
        {
            if (!places.TryAdd(list![i], i))
            {
                throw new GanttException($"The item at {i} in the list of the {what} appears more than once.");
            }
        }

        foreach (var (item, entry) in entries)
        {
            var listed = places.Remove(item, out var place);
            entry.Place = listed ? place : -1;
            (listed ? result.Moved : result.Removed).Add(item);
        }

        result.Arrived.AddRange(places.Select(static x => (x.Key, x.Value)));
        stale = false;
    }

    private void Classify(ItemChanges<TItem> result, TItem item, int place)
    {
        var index = place < 0 ? -1 : Search(item, place);
        if (entries.TryGetValue(item, out var entry))
        {
            entry.Place = index;
            (index < 0 ? result.Removed : result.Moved).Add(item);
        }
        else if (index >= 0)
        {
            result.Arrived.Add((item, index));
        }
    }

    private int Search(TItem item, int place)
    {
        var near = Math.Clamp(place, 0, Count);
        var shifted = Math.Clamp(place + shift, 0, Count);
        for (var i = 0; i <= Count; i++)
        {
            foreach (var index in (ReadOnlySpan<int>)[shifted + i, shifted - i, near + i, near - i])
            {
                if ((index >= 0) && (index < Count) && ReferenceEquals(list![index], item))
                {
                    shift = index - place;
                    return index;
                }
            }
        }

        return -1;
    }

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (hub.IsWriting)
        {
            stale |= !editing;
            editing = false;
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            hub.RequestReload();
            return;
        }

        foreach (var item in (e.OldItems ?? Array.Empty<TItem>()).OfType<TItem>())
        {
            Leave(item);
        }

        var place = e.NewStartingIndex < 0 ? Count - 1 : e.NewStartingIndex;
        foreach (var item in (e.NewItems ?? Array.Empty<TItem>()).OfType<TItem>())
        {
            Enter(item, place);
            place++;
        }

        hub.Sync();
    }

    private void Leave(TItem item)
    {
        if (entries.TryGetValue(item, out var entry))
        {
            entry.Place = -1;
        }

        touched[item] = -1;
    }

    private void Enter(TItem item, int place)
    {
        var last = entries.TryGetValue(item, out var entry) ? entry.Place : touched.GetValueOrDefault(item, -1);
        stale |= last >= 0;
        touched[item] = place;
        entry?.Place = place;
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (hub.IsWriting || (sender is not TItem item) || !entries.ContainsKey(item))
        {
            return;
        }

        if (!String.IsNullOrEmpty(e.PropertyName) && !Names.Contains(e.PropertyName))
        {
            return;
        }

        dirty.Add(item);
        hub.Sync();
    }

    private sealed class Entry(TKey key, int place)
    {
        public TKey Key { get; set; } = key;

        public int Place { get; set; } = place;
    }
}
