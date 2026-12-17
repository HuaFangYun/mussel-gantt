namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private readonly Dictionary<WorkCalendar, string> taskCalendarKeys = new(ReferenceEqualityComparer.Instance);

    private CalendarIndex? taskCalendarIndex;

    private int taskCalendarStamp;

    private int sentTaskCalendarStamp;

    private ScriptState? sentState;

    private WorkCalendar? sentCalendar;

    private object? sentTextsKey;

    private ImmutableArray<GanttResource> sentResources;

    private ImmutableArray<GanttCalendar> sentCalendars;

    internal void OnWindow(int originDay, int first, int last, int firstDay, int lastDay)
    {
        firstRow = Math.Max(0, first);
        LastRow = Math.Max(firstRow, last);
        firstDate = DayAt(originDay, firstDay);
        lastDate = DayAt(originDay, lastDay);
        StateHasChanged();
    }

    internal void OnTextSize(double size)
    {
        if (size > 0)
        {
            textSize = size;
            StateHasChanged();
        }
    }

    internal void OnBarHeight(double height)
    {
        if (height > 0)
        {
            barHeight = height;
            StateHasChanged();
        }
    }

    internal async Task<double> OnZoomAsync(int originDay, double width, int firstDay, int lastDay)
    {
        dayWidth = ClampDayWidth(width);
        firstDate = DayAt(originDay, firstDay);
        lastDate = DayAt(originDay, lastDay);
        if (IsBound(DayWidthChanged, nameof(DayWidth)))
        {
            dayWidthParameter = dayWidth;
        }

        StateHasChanged();
        await NotifyAsync(DayWidthChanged, dayWidth).ConfigureAwait(true);
        return Math.Round(dayWidth, 2);
    }

    internal async Task OnTableWidthAsync(double width)
    {
        tableWidth = Math.Max(MinTableWidth, width);
        if (IsBound(TableWidthChanged, nameof(TableWidth)))
        {
            tableWidthParameter = tableWidth;
        }

        StateHasChanged();
        await NotifyAsync(TableWidthChanged, tableWidth).ConfigureAwait(true);
    }

    internal async Task OnColumnWidthAsync(string id, double width)
    {
        var changed = false;
        var list = new List<GanttColumn>(columns.Count);
        foreach (var column in columns)
        {
            if (!changed && String.Equals(column.Id, id, StringComparison.Ordinal))
            {
                list.Add(column with { Width = Math.Max(MinColumnWidth, width) });
                changed = true;
            }
            else
            {
                list.Add(column);
            }
        }

        if (!changed)
        {
            return;
        }

        columns = list;
        StateHasChanged();
        await NotifyColumnsAsync().ConfigureAwait(true);
    }

    internal async Task OnToggleAsync(string id)
    {
        if (!snapshot.HasChildren(id))
        {
            return;
        }

        var removed = collapsed.Remove(id);
        collapsed = ReferenceEquals(removed, collapsed) ? collapsed.Add(id) : removed;
        StateHasChanged();
        await NotifyCollapsedAsync().ConfigureAwait(true);
    }

    internal async Task OnToggleResourceAsync(string id)
    {
        if (snapshot.FindResource(id) is null)
        {
            return;
        }

        var removed = collapsedResources.Remove(id);
        collapsedResources = ReferenceEquals(removed, collapsedResources) ? collapsedResources.Add(id) : removed;
        StateHasChanged();
        await NotifyCollapsedResourcesAsync().ConfigureAwait(true);
    }

    internal async Task OnScrolledAsync(int originDay, double leftDay, double top)
    {
        var left = Hourly ? TimeAt((long)Math.Floor((originDay + leftDay) * TimeSpan.MinutesPerDay)) : DayAt(originDay, (int)Math.Floor(leftDay)).ToDateTime(TimeOnly.MinValue);
        var position = new GanttScrollPosition(left, Math.Max(0, top));
        shownPosition = position;
        if (position == reportedPosition)
        {
            return;
        }

        reportedPosition = position;
        if (IsBound(ScrollPositionChanged, nameof(ScrollPosition)))
        {
            positionParameter = position;
        }

        await NotifyAsync(ScrollPositionChanged, position).ConfigureAwait(true);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            if (filterChanged)
            {
                filterChanged = false;
                await PruneSelectionAsync().ConfigureAwait(true);
                await RefreshCommandsAsync().ConfigureAwait(true);
            }

            if (dayWidthClamped)
            {
                dayWidthClamped = false;
                await NotifyAsync(DayWidthChanged, dayWidth).ConfigureAwait(true);
            }

            if (firstRender)
            {
                module = await Runtime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(true);
                if (IsDisposed)
                {
                    return;
                }

                self ??= DotNetObjectReference.Create(new GanttScriptBridge(this));
                var position = pendingScroll ?? new GanttScrollPosition(InitialDate(snapshot), 0);
                pendingScroll = null;
                shownPosition = position;
                var options = ScriptJson.ToElement(new ScriptOptions
                {
                    ScrollX = Axis.X(position.Date),
                    ScrollTop = position.Top,
                    MinDayWidth = ClampDayWidth(MinDayWidth),
                    MaxDayWidth = ClampDayWidth(ShownMaxDayWidth),
                    BandLimits = TimeScale.BandLimits,
                    HourBandLimits = TimeScale.HourBandLimits,
                    MinColumnWidth = MinColumnWidth,
                    MinTableWidth = MinTableWidth,
                    BarSpace = BarSpace,
                    DefaultDayWidth = ClampDayWidth(StandardDayWidth)
                });
                controller = await module.InvokeAsync<IJSObjectReference>("attach", Root, self, options, ScriptJson.ToElement(InitialScript())).ConfigureAwait(true);
                await SyncScriptAsync(controller).ConfigureAwait(true);
                return;
            }

            CompleteExportRender();
            if (controller is not { } current)
            {
                return;
            }

            await SyncScriptAsync(current).ConfigureAwait(true);
            if (pendingScroll is { } requested)
            {
                pendingScroll = null;
                shownPosition = requested;
                await current.InvokeVoidAsync("scrollTo", Axis.X(requested.Date), requested.Top).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        finally
        {
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
            }
        }
    }

    internal static ScriptCalendar CalendarOf(WorkCalendar work)
    {
        var days = new List<int>(work.ExceptionDays.Length * 2);
        var times = new List<int>();
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var number in work.ExceptionDays)
        {
            var date = DateOnly.FromDayNumber(number);
            var bounds = Bounds(work.WorkingTimesOf(date));
            days.Add(number);
            days.Add(bounds.Count > 0 ? 2 : 1);
            times.Add(number);
            times.Add(bounds.Count);
            times.AddRange(bounds);
        }

        foreach (var day in work.SpecifiedDays)
        {
            var key = day.Date.DayNumber.ToString(CultureInfo.InvariantCulture);
            if (!String.IsNullOrEmpty(day.Name))
            {
                names[key] = day.Name;
            }

            if (!String.IsNullOrEmpty(day.Color))
            {
                colors[key] = day.Color;
            }
        }

        var week = new List<IReadOnlyList<int>>(7);
        var off = new List<int>();
        for (var i = 0; i < 7; i++)
        {
            var bounds = Bounds(work.WeekTimes((DayOfWeek)i));
            week.Add(bounds);
            if (bounds.Count == 0)
            {
                off.Add(i);
            }
        }

        return new ScriptCalendar(off, days, names, colors) { WeekTimes = week, DayTimes = times, Nominal = Bounds(work.NominalTimes) };

        static List<int> Bounds(ImmutableArray<GanttWorkingTime> list)
        {
            var bounds = new List<int>(list.Length * 2);
            foreach (var time in list)
            {
                bounds.Add((int)time.Start.TotalMinutes);
                bounds.Add((int)time.End.TotalMinutes);
            }

            return bounds;
        }
    }

    private string? CalendarKey(WorkCalendar work)
    {
        if (!ReferenceEquals(taskCalendarIndex, snapshot.CalendarIndex))
        {
            taskCalendarIndex = snapshot.CalendarIndex;
            if (taskCalendarKeys.Count > 0)
            {
                taskCalendarKeys.Clear();
                taskCalendarStamp++;
            }
        }

        if (ReferenceEquals(work, snapshot.Work))
        {
            return null;
        }

        if (!taskCalendarKeys.TryGetValue(work, out var key))
        {
            key = (taskCalendarKeys.Count + 1).ToString(CultureInfo.InvariantCulture);
            taskCalendarKeys[work] = key;
            taskCalendarStamp++;
        }

        return key;
    }

    private Dictionary<string, ScriptCalendar> TaskCalendars()
    {
        var calendars = new Dictionary<string, ScriptCalendar>(taskCalendarKeys.Count, StringComparer.Ordinal);
        foreach (var (work, key) in taskCalendarKeys)
        {
            calendars[key] = CalendarOf(work);
        }

        return calendars;
    }

    private ScriptState CurrentState() =>
        new(ReadOnly, CommitMode == GanttCommitMode.Wait, ElementClicked.HasDelegate || ElementDoubleClicked.HasDelegate, ShowDependencies && ShowsTimeline && !ByResource, ValidationMode == GanttValidationMode.Revert, (int)FirstDayOfWeek, FillHandleEnabled && !ReadOnly, !ReadOnly && Gantt.CanChangeTasks && !ByResource, ShowTotalRow)
        {
            Hourly = Hourly,
            MaxDayWidth = ClampDayWidth(ShownMaxDayWidth),
            DurationUnit = (int)ShownDurationUnit,
            ByResource = ByResource,
            Drops = Drops
        };

    private List<string> ResourceNames() => [.. snapshot.Resources.Select(static x => x.Name)];

    private List<string> CalendarNames() => [.. snapshot.Calendars.Select(CalendarName)];

    private object TextsKey(MusselGanttOptions options) => (language, uiCulture.Name, options);

    private ScriptInitial InitialScript()
    {
        var options = Gantt.EffectiveOptions;
        sentState = CurrentState();
        sentCalendar = snapshot.Work;
        sentTaskCalendarStamp = taskCalendarStamp;
        sentResources = snapshot.Resources;
        sentCalendars = snapshot.Calendars;
        sentTextsKey = TextsKey(options);
        sentCommands = ScriptCommands();
        return new ScriptInitial(sentState, CalendarOf(snapshot.Work), TaskCalendars(), ResourceNames(), CalendarNames(), TextsOf(options), sentCommands);
    }

    private async Task SyncScriptAsync(IJSObjectReference current)
    {
        try
        {
            var state = CurrentState();
            if (state != sentState)
            {
                sentState = state;
                await current.InvokeVoidAsync("setState", ScriptJson.ToElement(state)).ConfigureAwait(true);
            }

            if (!ReferenceEquals(snapshot.Work, sentCalendar))
            {
                sentCalendar = snapshot.Work;
                await current.InvokeVoidAsync("setCalendar", ScriptJson.ToElement(CalendarOf(snapshot.Work))).ConfigureAwait(true);
            }

            if (taskCalendarStamp != sentTaskCalendarStamp)
            {
                sentTaskCalendarStamp = taskCalendarStamp;
                await current.InvokeVoidAsync("setTaskCalendars", ScriptJson.ToElement(TaskCalendars())).ConfigureAwait(true);
            }

            if (sentResources.IsDefault || (sentResources != snapshot.Resources))
            {
                sentResources = snapshot.Resources;
                await current.InvokeVoidAsync("setResources", ScriptJson.ToElement(ResourceNames())).ConfigureAwait(true);
            }

            if (sentCalendars.IsDefault || (sentCalendars != snapshot.Calendars))
            {
                sentCalendars = snapshot.Calendars;
                await current.InvokeVoidAsync("setCalendarNames", ScriptJson.ToElement(CalendarNames())).ConfigureAwait(true);
            }

            var options = Gantt.EffectiveOptions;
            var textsKey = TextsKey(options);
            if (!Equals(textsKey, sentTextsKey))
            {
                sentTextsKey = textsKey;
                await current.InvokeVoidAsync("setTexts", ScriptJson.ToElement(TextsOf(options))).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }

        await PushCommandsAsync().ConfigureAwait(true);
        await PushMovableAsync().ConfigureAwait(true);
    }

    private ScriptTexts TextsOf(MusselGanttOptions options)
    {
        var format = language.Culture.DateTimeFormat;
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kind in Enum.GetValues<GanttReasonKind>())
        {
            reasons[ScriptCalls.KindName(kind)] = options.ReasonTemplate(kind, uiCulture);
        }

        return new ScriptTexts
        {
            DatePattern = format.ShortDatePattern,
            EditDatePattern = language.EditDateFormat,
            DateSeparator = format.DateSeparator,
            EraName = format.GetEraName(1),
            DayNames = format.AbbreviatedDayNames,
            MonthNames = [.. format.MonthNames.Take(12)],
            AbbreviatedMonthNames = [.. format.AbbreviatedMonthNames.Take(12)],
            DateWithDay = language.DateWithDayFormat,
            DateTime = language.DateTimeFormat,
            WorkingDayUnit = language.WorkingDayUnit,
            WorkingHourUnit = language.WorkingHourUnit,
            WorkingMinuteUnit = language.WorkingMinuteUnit,
            Reasons = reasons,
            DependencyTypes = [.. Enum.GetValues<GanttDependencyType>().Select(x => options.DependencyTypeName(x, uiCulture))],
            Modes = [.. Enum.GetValues<GanttTaskMode>().Select(x => options.ModeName(x, uiCulture))],
            ConstraintTypes = [.. Enum.GetValues<GanttConstraintType>().Select(x => options.ConstraintTypeName(x, uiCulture))],
            YearMonth = language.YearMonthFormat,
            ListSeparator = language.ListSeparator,
            ListSeparators = language.ListSeparators,
            TodayText = options.Text(uiCulture, static x => x.TodayText),
            CellInputLabel = options.Text(uiCulture, static x => x.CellInputLabel),
            DependencyTitle = options.Text(uiCulture, static x => x.DependencyTitle),
            PredecessorLabel = options.Text(uiCulture, static x => x.PredecessorLabel),
            SuccessorLabel = options.Text(uiCulture, static x => x.SuccessorLabel),
            TypeLabel = options.Text(uiCulture, static x => x.TypeLabel),
            LagLabel = options.Text(uiCulture, static x => x.LagLabel),
            DeleteText = options.Text(uiCulture, static x => x.DeleteText),
            OkText = options.Text(uiCulture, static x => x.OkText),
            CancelText = options.Text(uiCulture, static x => x.CancelText),
            ConfirmText = options.Text(uiCulture, static x => x.ConfirmText),
            YesText = yesText,
            NoText = noText
        };
    }

    private static DateOnly DayAt(int originDay, int day) =>
        DateOnly.FromDayNumber((int)Math.Clamp((long)originDay + day, 0, DateOnly.MaxValue.DayNumber));

    private static DateTime MinuteAt(long minutes) =>
        new(Math.Clamp(minutes, 0, DateTime.MaxValue.Ticks / TimeSpan.TicksPerMinute) * TimeSpan.TicksPerMinute);

    private DateTime TimeAt(long value) =>
        Hourly ? MinuteAt(value) : DateOnly.FromDayNumber((int)Math.Clamp(value, 0, DateOnly.MaxValue.DayNumber)).ToDateTime(TimeOnly.MinValue);

    private static async Task NotifyAsync<T>(EventCallback<T> callback, T value)
    {
        if (callback.HasDelegate)
        {
            await callback.InvokeAsync(value).ConfigureAwait(true);
        }
    }

    private Task NotifyColumnsAsync()
    {
        if (IsBound(ColumnsChanged, nameof(Columns)))
        {
            columnsParameter = columns;
        }

        return NotifyAsync(ColumnsChanged, columns);
    }

    private Task NotifyCollapsedAsync()
    {
        if (IsBound(CollapsedIdsChanged, nameof(CollapsedIds)))
        {
            collapsedParameter = collapsed;
        }

        return NotifyAsync(CollapsedIdsChanged, collapsed);
    }

    private Task NotifyCollapsedResourcesAsync()
    {
        if (IsBound(CollapsedResourceIdsChanged, nameof(CollapsedResourceIds)))
        {
            collapsedResourcesParameter = collapsedResources;
        }

        return NotifyAsync(CollapsedResourceIdsChanged, collapsedResources);
    }

    private Task ReleaseAsync()
    {
        var attached = controller;
        var loaded = module;
        controller = null;
        module = null;
        return ScriptCalls.ReleaseAsync(attached, loaded);
    }
}
