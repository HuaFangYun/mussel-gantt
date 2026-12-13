namespace MusselGantt;

using Microsoft.AspNetCore.Components;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    internal static readonly ScriptExternal NoExternal = new([], [], []);

    [Parameter]
    public bool DropEnabled { get; set; } = true;

    private bool Drops => DropEnabled && !ReadOnly && Gantt.CanChangeTasks && ShowsTimeline;

    internal ScriptExternal ExternalRows(int stamp)
    {
        var current = Gantt.Snapshot;
        if (!Drops || (stamp != rowStamp))
        {
            return NoExternal;
        }

        var refused = new List<ScriptRefusal>();
        var calendars = new int[ByResource ? layout.Count : 0];
        var works = new List<WorkCalendar>();
        if (ByResource)
        {
            var probe = DropProbe(null);
            var before = current.WorkOf(probe);
            var known = new Dictionary<int, int>();
            var text = Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.NotAllowed)).Message ?? string.Empty;
            for (var index = 0; index < calendars.Length; index++)
            {
                var key = DropKey(index);
                calendars[index] = -1;
                if (key == NoDrop)
                {
                    AddRefusal(refused, index, text);
                    continue;
                }

                if (key < 0)
                {
                    continue;
                }

                if (!known.TryGetValue(key, out var calendar))
                {
                    calendar = WorkIndex(works, before, current.WorkOf(DropProbe(current.Resources[key].Id)));
                    known[key] = calendar;
                }

                calendars[index] = calendar;
            }
        }
        else
        {
            var texts = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (var index = 0; index < layout.Count; index++)
            {
                var row = layout[index];
                if ((row < 0) || (DropParent(current, row) is not { } parentId))
                {
                    continue;
                }

                if (!texts.TryGetValue(parentId, out var text))
                {
                    text = Allows(parentId, GanttTaskPermissions.Other) ? null : Gantt.EffectiveOptions.Localize(Reason(GanttReasonKind.NotAllowed)).Message;
                    texts[parentId] = text;
                }

                if (text is not null)
                {
                    AddRefusal(refused, index, text);
                }
            }
        }

        return new ScriptExternal(refused, calendars, [.. works.Select(CalendarOf)]);
    }

    internal async Task<ScriptCommitResult> CommitDropAsync(ScriptDropItem item, long start, bool calendarDays, int row, int stamp, int rejectionsSeen, GanttSelection? selection)
    {
        GanttTask? task = null;
        var result = await CommitAsync(
            GanttOperation.Drop,
            rejectionsSeen,
            selection,
            true,
            () =>
            {
                var current = Gantt.Snapshot;
                var date = Dates.Day(TimeAt(start));
                task = null;
                var refusal = PlaceDrop(current, row, stamp, out var parentId, out var beforeId, out var resourceId);
                if (refusal is null)
                {
                    try
                    {
                        task = DroppedTask(current, item, start, calendarDays, parentId, resourceId);
                    }
                    catch (GanttException ex)
                    {
                        refusal = ex.Reason ?? new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [DateText(date)] };
                    }
                }

                return Plan(refusal, editor => editor.AddTask(task!, beforeId), task?.Id, date, GanttOperation.Drop, item.Value);
            },
            async changes =>
            {
                var args = new GanttTaskAddingEventArgs(GanttOperation.Drop, task!, item.Value, changes);
                await TaskAdding.InvokeAsync(args).ConfigureAwait(true);
                return Canceled(args.Cancel, args.Reason);
            },
            changes => TaskAdded.InvokeAsync(new GanttTaskAddedEventArgs(GanttOperation.Drop, changes.After.Find(task!.Id) ?? task, item.Value, changes))).ConfigureAwait(true);
        await SelectAddedAsync(result).ConfigureAwait(true);
        return result;
    }

    private static void AddRefusal(List<ScriptRefusal> refused, int row, string text)
    {
        if ((refused.Count > 0) && (refused[^1].To == row - 1) && String.Equals(refused[^1].Reason, text, StringComparison.Ordinal))
        {
            refused[^1] = refused[^1] with { To = row };
        }
        else
        {
            refused.Add(new ScriptRefusal(row, row, text));
        }
    }

    private static GanttTask DropProbe(string? resourceId) =>
        new() { Id = string.Empty, Name = string.Empty, Start = DateTime.MinValue, Finish = DateTime.MinValue, Assignments = resourceId is null ? [] : [new GanttAssignment(resourceId)] };

    private GanttReason? PlaceDrop(GanttSnapshot current, int row, int stamp, out string? parentId, out string? beforeId, out string? resourceId)
    {
        parentId = null;
        beforeId = null;
        resourceId = null;
        if (!Drops)
        {
            return Reason(GanttReasonKind.NotAllowed);
        }

        if ((stamp != rowStamp) || (row >= layout.Count))
        {
            return Reason(GanttReasonKind.Changed);
        }

        if (ByResource)
        {
            var key = row < 0 ? NoDrop : DropKey(row);
            if (key == NoDrop)
            {
                return Reason(GanttReasonKind.NotAllowed);
            }

            resourceId = key >= 0 ? current.Resources[key].Id : null;
            return null;
        }

        var above = row < 0 ? RowLayout.TotalRow : layout[row];
        var aboveId = above >= 0 ? current.Tasks[above].Id : above == RowLayout.EmptyRow ? LastShownTask(current)?.Id : null;
        (parentId, beforeId) = DropTarget(current, aboveId, []);
        return (parentId is null) || Allows(parentId, GanttTaskPermissions.Other) ? null : Reason(GanttReasonKind.NotAllowed);
    }

    private GanttTask DroppedTask(GanttSnapshot current, ScriptDropItem item, long start, bool calendarDays, string? parentId, string? resourceId)
    {
        var (amount, unit) = (item.Duration is { } given) && (given >= 0) && Double.IsFinite(given)
            ? (given, item.Unit ?? ShownDurationUnit)
            : (1d, Hourly ? GanttDurationUnit.WorkingHours : GanttDurationUnit.WorkingDays);
        if (amount > TextFormats.DurationLimit(unit))
        {
            throw new GanttException("The duration is out of range.") { Reason = new GanttReason(GanttReasonKind.OutOfRange) { Arguments = [TextFormats.Duration(amount, unit, language)] } };
        }

        var task = DropProbe(resourceId) with
        {
            Id = Gantt.NewTaskId(),
            Name = item.Name ?? string.Empty,
            ParentId = parentId,
            Color = (item.Color is { } color) && ColorValues.IsColor(color) ? color : null
        };
        var (from, finish, milestone) = DropRange(current.WorkOf(task), Hourly, start, amount, unit, calendarDays);
        return task with { Kind = milestone ? GanttTaskKind.Milestone : GanttTaskKind.Task, Start = from, Finish = finish };
    }

    internal static (DateTime Start, DateTime Finish, bool Milestone) DropRange(WorkCalendar work, bool hourly, long start, double amount, GanttDurationUnit unit, bool calendarDays)
    {
        var days = unit == GanttDurationUnit.WorkingDays;
        var minutes = days ? 0 : (long)Math.Round(unit == GanttDurationUnit.WorkingHours ? amount * 60 : amount, MidpointRounding.AwayFromZero);
        var milestone = days ? amount == 0 : minutes == 0;
        DateOnly day;
        DateTime from;
        if (hourly)
        {
            if ((start < 0) || (start > DateTime.MaxValue.Ticks / TimeSpan.TicksPerMinute))
            {
                throw Dates.OutOfRange();
            }

            from = MinuteAt(start);
            if (!calendarDays)
            {
                from = work.Snap(from, milestone ? TimeSide.Point : TimeSide.Start);
            }

            day = Dates.Day(from);
        }
        else
        {
            if ((start < 0) || (start > Dates.MaxDay))
            {
                throw Dates.OutOfRange();
            }

            day = DateOnly.FromDayNumber((int)start);
            if (!calendarDays)
            {
                day = work.Add(day, 0);
            }

            from = work.Place(day, milestone);
        }

        if (milestone)
        {
            return (from, from, true);
        }

        DateTime finish;
        if (!days)
        {
            finish = calendarDays ? Dates.Add(from, new TimeSpan(minutes * TimeSpan.TicksPerMinute)) : work.AddTime(from, minutes * TimeSpan.TicksPerMinute, TimeSide.Finish);
        }
        else if (!calendarDays)
        {
            finish = ScheduleRules.FinishFrom(work, from, amount);
        }
        else if (hourly)
        {
            finish = Dates.Add(from, new TimeSpan((long)Math.Round(amount * 1440, MidpointRounding.AwayFromZero) * TimeSpan.TicksPerMinute));
        }
        else
        {
            finish = work.DayEnd(Dates.AddDays(day, (long)Math.Ceiling(amount) - 1));
        }

        return (from, finish, false);
    }
}
