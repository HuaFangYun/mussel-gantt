namespace MusselGantt.Internal;

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal readonly record struct RowMove(int Slot, int Removed, int Added, int Before);

internal sealed class RowTable
{
    public const int MoveLimit = 64;

    private readonly int[] slots;

    private readonly int[] rows;

    private RowTable(int[] slots, int[] rows)
    {
        this.slots = slots;
        this.rows = rows;
    }

    public ReadOnlySpan<int> Slots => slots;

    public static (RowTable Rows, ImmutableArray<GanttTask> Items) Of(TaskTable tasks)
    {
        int[] slots = [.. tasks.Subtree(TaskTable.Root).Skip(1)];
        var rows = new int[tasks.Numbers.Count];
        Array.Fill(rows, -1);
        var items = new GanttTask[slots.Length];
        for (var row = 0; row < slots.Length; row++)
        {
            rows[slots[row]] = row;
            items[row] = tasks[slots[row]].Task;
        }

        return (new RowTable(slots, rows), ImmutableCollectionsMarshal.AsImmutableArray(items));
    }

    public int SlotAt(int row) => slots[row];

    public int RowOf(int slot) => (slot >= 0) && (slot < rows.Length) ? rows[slot] : -1;

    public (RowTable Rows, ImmutableArray<GanttTask> Items) After(IReadOnlyList<RowMove> moves, TaskTable tasks, ImmutableArray<GanttTask> source)
    {
        if (moves.Count > MoveLimit)
        {
            return Of(tasks);
        }

        List<Piece> pieces = slots.Length > 0 ? [new Piece(0, slots.Length, -1)] : [];
        var removed = new List<Piece>();
        foreach (var move in moves)
        {
            List<Piece> block = [new(0, 1, move.Slot)];
            if (move.Removed > 0)
            {
                var start = Split(pieces, move.Slot);
                var end = SplitAfter(pieces, start, move.Removed);
                block = pieces.GetRange(start, end - start);
                pieces.RemoveRange(start, end - start);
            }

            if (move.Added > 0)
            {
                pieces.InsertRange(move.Before < 0 ? pieces.Count : Split(pieces, move.Before), block);
            }
            else
            {
                removed.AddRange(block);
            }
        }

        if (InPlace(pieces))
        {
            return (new RowTable(slots, rows), source);
        }

        var newRows = new int[Math.Max(rows.Length, tasks.Numbers.Count)];
        rows.CopyTo(newRows, 0);
        Array.Fill(newRows, -1, rows.Length, newRows.Length - rows.Length);
        foreach (var piece in removed.Where(static x => x.Slot < 0))
        {
            foreach (var slot in slots.AsSpan(piece.Start, piece.Count))
            {
                newRows[slot] = -1;
            }
        }

        var newSlots = new int[tasks.Count];
        var items = new GanttTask[tasks.Count];
        var position = 0;
        foreach (var piece in pieces)
        {
            if (piece.Slot < 0)
            {
                slots.AsSpan(piece.Start, piece.Count).CopyTo(newSlots.AsSpan(position));
                source.AsSpan(piece.Start, piece.Count).CopyTo(items.AsSpan(position));
            }
            else
            {
                newSlots[position] = piece.Slot;
                items[position] = tasks[piece.Slot].Task;
            }

            var end = position + piece.Count;
            if ((piece.Slot < 0) && (piece.Start == position))
            {
                position = end;
                continue;
            }

            for (; position < end; position++)
            {
                newRows[newSlots[position]] = position;
            }
        }

        return (new RowTable(newSlots, newRows), ImmutableCollectionsMarshal.AsImmutableArray(items));
    }

    private static int SplitAfter(List<Piece> pieces, int index, int count)
    {
        while ((index < pieces.Count) && (count >= pieces[index].Count))
        {
            count -= pieces[index].Count;
            index++;
        }

        if (count == 0)
        {
            return index;
        }

        var piece = pieces[index];
        pieces[index] = piece with { Count = count };
        pieces.Insert(index + 1, new Piece(piece.Start + count, piece.Count - count, -1));
        return index + 1;
    }

    private bool InPlace(List<Piece> pieces)
    {
        var next = 0;
        foreach (var piece in pieces)
        {
            if ((piece.Slot >= 0) || (piece.Start != next))
            {
                return false;
            }

            next += piece.Count;
        }

        return next == slots.Length;
    }

    private int Split(List<Piece> pieces, int slot)
    {
        var row = RowOf(slot);
        for (var i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (piece.Slot == slot)
            {
                return i;
            }

            if ((piece.Slot < 0) && (row >= piece.Start) && (row < piece.Start + piece.Count))
            {
                return SplitAfter(pieces, i, row - piece.Start);
            }
        }

        throw new UnreachableException();
    }

    private readonly record struct Piece(int Start, int Count, int Slot);
}
