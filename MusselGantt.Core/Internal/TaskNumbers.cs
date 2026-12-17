namespace MusselGantt.Internal;

using System.Collections.Concurrent;

internal sealed class TaskNumbers
{
    private readonly ConcurrentDictionary<string, int> slots;

    private readonly List<string?> ids;

    public TaskNumbers()
        : this(new ConcurrentDictionary<string, int>(1, 31, StringComparer.Ordinal), [string.Empty])
    {
    }

    private TaskNumbers(ConcurrentDictionary<string, int> slots, List<string?> ids)
    {
        this.slots = slots;
        this.ids = ids;
    }

    public int Count => ids.Count;

    public bool TryGet(string id, out int slot) => slots.TryGetValue(id, out slot);

    public string? IdOf(int slot) => ids[slot];

    public int Take(string id)
    {
        if (!slots.TryGetValue(id, out var slot))
        {
            slot = ids.Count;
            ids.Add(id);
            slots[id] = slot;
        }

        return slot;
    }

    public TaskNumbers Renamed(string id, string newId)
    {
        var renamedSlots = new ConcurrentDictionary<string, int>(slots, StringComparer.Ordinal);
        List<string?> renamedIds = [.. ids];
        if (renamedSlots.TryRemove(newId, out var unused))
        {
            renamedIds[unused] = null;
        }

        if (renamedSlots.TryRemove(id, out var slot))
        {
            renamedSlots[newId] = slot;
            renamedIds[slot] = newId;
        }

        return new TaskNumbers(renamedSlots, renamedIds);
    }
}
