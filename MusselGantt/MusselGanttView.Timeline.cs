namespace MusselGantt;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const double LabelGap = 6;

    private const double BaseMarkHalf = 3;

    private const double RowCalendarDayWidth = 4;

    private BarRowData? totalBar;

    private BarRowData? previousTotalBar;

    private RenderFragment TimelineHead => builder =>
    {
        builder.OpenComponent<GanttScaleView>(0);
        builder.AddComponentParameter(1, nameof(GanttScaleView.Axis), Axis);
        builder.AddComponentParameter(11, nameof(GanttScaleView.Hourly), Hourly);
        builder.AddComponentParameter(2, nameof(GanttScaleView.FirstDay), FirstDay);
        builder.AddComponentParameter(3, nameof(GanttScaleView.LastDay), LastDay);
        builder.AddComponentParameter(4, nameof(GanttScaleView.Language), language);
        builder.AddComponentParameter(5, nameof(GanttScaleView.Work), snapshot.Work);
        builder.AddComponentParameter(6, nameof(GanttScaleView.StatusDate), snapshot.StatusDate);
        builder.AddComponentParameter(7, nameof(GanttScaleView.WeekStart), FirstDayOfWeek);
        builder.AddComponentParameter(8, nameof(GanttScaleView.RowHeight), RowHeight);
        builder.AddComponentParameter(9, nameof(GanttScaleView.TextSize), textSize);
        builder.AddComponentParameter(10, nameof(GanttScaleView.Markers), Markers);
        builder.CloseComponent();
    };

    private RenderFragment TimelineBody => builder =>
    {
        builder.OpenElement(0, "svg");
        builder.AddAttribute(1, "class", "mussel-gantt-chart");
        builder.AddAttribute(2, "width", Svg.Number(Axis.Width));
        builder.AddAttribute(3, "height", Svg.Number(BodyHeight));
        AddDefs(builder, Arrows);
        AddChart(builder, new ChartFrame(FirstDay, LastDay, RenderFirst, layout.Count == 0 ? -1 : RenderLast, BodyHeight, Arrows, HatchPrefix, CurrentTaskPath(), ShownCriticalPath()));
        builder.CloseElement();
    };

    private RenderFragment Indicators => builder =>
    {
        if (layout.Count == 0)
        {
            return;
        }

        for (var block = FirstBlock; block <= LastBlock; block++)
        {
            var first = block * BlockSize;
            var last = Math.Min(RenderLast, first + BlockSize - 1);
            var items = new List<IndicatorItem>(last - first + 1);
            for (var index = first; index <= last; index++)
            {
                var row = layout[index];
                if ((RowBar(row) is { } data) && (data.Right > 0) && (data.Left < Axis.Width))
                {
                    items.Add(new IndicatorItem(index, data.Left, data.Right, data.Tooltip, KeyOf(index), data.Tentative, RowTop(index)));
                }
            }

            builder.OpenComponent<GanttIndicatorBlock>(0);
            builder.SetKey(block);
            builder.AddComponentParameter(1, nameof(GanttIndicatorBlock.Items), items);
            builder.AddComponentParameter(2, nameof(GanttIndicatorBlock.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    };

    private LinkData?[] links = [];

    private object? linksKey;

    private (GanttSnapshot Snapshot, string Id, TaskPathView View)? taskPath;

    private (GanttSnapshot Snapshot, int Limit, bool Multiple, CriticalPathView View)? criticalPath;

    private LinkMarkers Arrows => field ??= new LinkMarkers(kind => kind.Length == 0 ? $"mussel-gantt-arrow-{viewId}" : $"mussel-gantt-arrow-{kind}-{viewId}", true, true);

    private string HatchPrefix => field ??= $"mussel-gantt-hatch-{viewId}-";

    private static void AddVerticalLine(RenderTreeBuilder builder, int sequence, string classes, double x, double top, double bottom)
    {
        builder.OpenElement(sequence, "line");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "x1", Svg.Number(x));
        builder.AddAttribute(sequence + 3, "x2", Svg.Number(x));
        builder.AddAttribute(sequence + 4, "y1", Svg.Number(top));
        builder.AddAttribute(sequence + 5, "y2", Svg.Number(bottom));
        builder.CloseElement();
    }

    private static void AddDefs(RenderTreeBuilder builder, LinkMarkers arrows)
    {
        builder.OpenElement(200, "defs");
        foreach (var (id, classes) in arrows.Defs)
        {
            AddMarker(builder, id, classes);
        }

        builder.CloseElement();
    }

    private CriticalPathView CriticalPathOf()
    {
        if ((criticalPath is { } cached) && ReferenceEquals(cached.Snapshot, snapshot) && (cached.Limit == CriticalSlackLimit) && (cached.Multiple == MultipleCriticalPaths))
        {
            return cached.View;
        }

        var view = new CriticalPathView(snapshot.GetCriticalPath(CriticalSlackLimit, MultipleCriticalPaths));
        criticalPath = (snapshot, CriticalSlackLimit, MultipleCriticalPaths, view);
        return view;
    }

    private CriticalPathView? ShownCriticalPath() => showCriticalPath ? CriticalPathOf() : null;

    private TaskPathView? CurrentTaskPath()
    {
        if (!showTaskPath || (Selection.ActiveTaskId is not { } id) || (snapshot.Find(id) is null))
        {
            return null;
        }

        if ((taskPath is { } cached) && ReferenceEquals(cached.Snapshot, snapshot) && String.Equals(cached.Id, id, StringComparison.Ordinal))
        {
            return cached.View;
        }

        var view = new TaskPathView(snapshot, id, snapshot.GetTaskPath(id));
        taskPath = (snapshot, id, view);
        return view;
    }

    private void AddChart(RenderTreeBuilder builder, ChartFrame frame)
    {
        var first = Axis.DateAt(frame.FirstDay);
        var last = Axis.DateAt(frame.LastDay);
        var left = Axis.X(first);
        var right = Axis.XEnd(last);
        var rows = frame.LastRow >= frame.FirstRow;
        var top = RowTop(frame.FirstRow);
        var bottom = rows ? RowTop(frame.LastRow) + RowSpan(frame.LastRow) : 0;
        builder.OpenComponent<GanttOffDaysView>(4);
        builder.AddComponentParameter(5, nameof(GanttOffDaysView.Axis), Axis);
        builder.AddComponentParameter(14, nameof(GanttOffDaysView.Hourly), Hourly);
        builder.AddComponentParameter(6, nameof(GanttOffDaysView.FirstDay), frame.FirstDay);
        builder.AddComponentParameter(7, nameof(GanttOffDaysView.LastDay), frame.LastDay);
        builder.AddComponentParameter(8, nameof(GanttOffDaysView.Work), snapshot.Work);
        builder.AddComponentParameter(9, nameof(GanttOffDaysView.Height), frame.Height);
        builder.CloseComponent();
        if (rows)
        {
            AddRowCalendars(builder, frame, first, last);
        }

        AddBands(builder, frame, left, right);
        if (rows && layout.ByResource)
        {
            AddLoads(builder, frame, first, last);
        }

        AddGridLines(builder, frame, first, last, left, right, top, bottom);
        AddMarkers(builder, first, last, top, bottom);
        if (rows && (ShownBaseline() is not null))
        {
            builder.OpenElement(800, "g");
            builder.AddAttribute(801, "class", "mussel-gantt-baselines");
            AddBaselines(builder, frame, left, right);
            builder.CloseElement();
        }

        builder.OpenElement(10, "g");
        builder.AddAttribute(11, "class", "mussel-gantt-links");
        if (ShowDependencies && rows)
        {
            AddLinks(builder, frame, left, right);
        }

        builder.CloseElement();
        if (rows && (ShownPreview is not null))
        {
            builder.OpenElement(820, "g");
            builder.AddAttribute(821, "class", "mussel-gantt-origins");
            AddOrigins(builder, frame, left, right);
            builder.CloseElement();
        }

        builder.OpenElement(12, "g");
        builder.AddAttribute(13, "class", "mussel-gantt-bars");
        if (rows)
        {
            AddBars(builder, frame, left, right);
        }

        builder.CloseElement();
        if (ShowToday && (today >= first) && (today <= last))
        {
            AddVerticalLine(builder, 20, "mussel-gantt-today", Hourly ? Axis.X(now) : Axis.X(today) + (Axis.DayWidth / 2), top, bottom);
        }

        if ((snapshot.StatusDate is { } status) && (Dates.EndDay(status) >= first) && (Dates.EndDay(status) <= last))
        {
            AddVerticalLine(builder, 30, "mussel-gantt-status", Place.End(status), top, bottom);
        }

        if (ShowProgressLine && rows && (progressAsOf is { } asOf))
        {
            AddProgressLine(builder, frame, Place.End(asOf), top, bottom);
        }
    }

    private void AddProgressLine(RenderTreeBuilder builder, ChartFrame frame, double x, double top, double bottom)
    {
        var half = RowHeight / 2.0;
        var points = new StringBuilder();
        points.Append(Svg.Number(x)).Append(',').Append(Svg.Number(top));
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            var data = RowBar(layout[index]);
            var bend = (data is not null) && (data.Schedule != GanttScheduleState.OnSchedule) ? data.Point : x;
            points.Append(' ').Append(Svg.Number(bend)).Append(',').Append(Svg.Number(RowTop(index) + half));
        }

        points.Append(' ').Append(Svg.Number(x)).Append(',').Append(Svg.Number(bottom));
        builder.OpenElement(40, "polyline");
        builder.AddAttribute(41, "class", "mussel-gantt-progress-line");
        builder.AddAttribute(42, "points", points.ToString());
        builder.CloseElement();
    }

    private static void AddMarker(RenderTreeBuilder builder, string id, string classes)
    {
        builder.OpenElement(210, "marker");
        builder.AddAttribute(211, "id", id);
        builder.AddAttribute(212, "class", classes);
        builder.AddAttribute(213, "viewBox", "0 0 8 8");
        builder.AddAttribute(214, "refX", "8");
        builder.AddAttribute(215, "refY", "4");
        builder.AddAttribute(216, "markerWidth", "8");
        builder.AddAttribute(217, "markerHeight", "8");
        builder.AddAttribute(218, "markerUnits", "userSpaceOnUse");
        builder.AddAttribute(219, "orient", "auto");
        builder.OpenElement(220, "path");
        builder.AddAttribute(221, "d", "M0 0L8 4L0 8z");
        builder.CloseElement();
        builder.CloseElement();
    }

    private void AddRowCalendars(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last)
    {
        if (Axis.DayWidth < RowCalendarDayWidth)
        {
            return;
        }

        var project = snapshot.Work;
        var hours = GanttOffDaysView.ShowsHours(Axis, Hourly);

        var path = new StringBuilder();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            if (RowCalendarAt(layout[index]) is not { } work)
            {
                continue;
            }

            var top = RowTop(index);
            for (var date = first; date <= last; date = date.AddDays(1))
            {
                if (RowCalendarDiffers(project, work, date, hours))
                {
                    if (hours)
                    {
                        AppendDifference(path, date, project.WorkingTimesOf(date), work.WorkingTimesOf(date), top);
                    }
                    else
                    {
                        GanttOffDaysView.AppendGap(path, Axis, date, TimeSpan.Zero, TimeSpan.FromDays(1), top, RowHeight);
                    }
                }

                if (date == DateOnly.MaxValue)
                {
                    break;
                }
            }
        }

        if (path.Length == 0)
        {
            return;
        }

        builder.OpenElement(300, "path");
        builder.AddAttribute(301, "class", "mussel-gantt-row-off");
        builder.AddAttribute(302, "d", path.ToString());
        builder.CloseElement();
    }

    private static bool RowCalendarDiffers(WorkCalendar project, WorkCalendar work, DateOnly date, bool hours) =>
        project.IsWorking(date) && (hours ? !work.Covers(project, date) : !work.IsWorking(date));

    private WorkCalendar? RowCalendarAt(int row)
    {
        if ((row < 0) || (snapshot.SizeAt(row) > 1))
        {
            return null;
        }

        var work = snapshot.WorkAt(row);
        return ReferenceEquals(work, snapshot.Work) ? null : work;
    }

    private void AppendDifference(StringBuilder path, DateOnly date, ImmutableArray<GanttWorkingTime> project, ImmutableArray<GanttWorkingTime> own, double top)
    {
        foreach (var time in project)
        {
            var from = time.Start;
            foreach (var kept in own)
            {
                if ((kept.End <= from) || (kept.Start >= time.End))
                {
                    continue;
                }

                GanttOffDaysView.AppendGap(path, Axis, date, from, kept.Start, top, RowHeight);
                from = kept.End > from ? kept.End : from;
            }

            GanttOffDaysView.AppendGap(path, Axis, date, from, time.End, top, RowHeight);
        }
    }

    private void AddBands(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            var row = layout[index];
            string? color;
            if (row is RowLayout.TotalRow or RowLayout.UnassignedRow)
            {
                color = null;
            }
            else if (row == RowLayout.ResourceRow)
            {
                color = ResourceColor(snapshot.Resources[layout.ResourceAt(index)].Id);
            }
            else if ((row >= 0) && (snapshot.SizeAt(row) > 1))
            {
                color = colors.TryGetValue(snapshot.Tasks[row].Id, out var resolved) ? ColorValue(resolved) : null;
            }
            else
            {
                continue;
            }

            builder.OpenElement(400, "rect");
            builder.AddAttribute(401, "class", "mussel-gantt-band");
            builder.AddAttribute(402, "x", Svg.Number(left));
            builder.AddAttribute(403, "y", Svg.Number(RowTop(index)));
            builder.AddAttribute(404, "width", Svg.Number(right - left));
            builder.AddAttribute(405, "height", RowSpan(index));
            if (color is not null)
            {
                builder.AddAttribute(406, "style", $"--mussel-gantt-c:{color}");
            }

            builder.CloseElement();
        }
    }

    private void AddGridLines(RenderTreeBuilder builder, ChartFrame frame, DateOnly first, DateOnly last, double left, double right, double top, double bottom)
    {
        if (bottom <= top)
        {
            return;
        }

        if (GridLines is GanttGridLines.Lower or GanttGridLines.Both)
        {
            AddBoundaries(builder, 500, "mussel-gantt-grid-lower", TimeScale.Lower(band), first, last, top, bottom);
        }

        if (GridLines is GanttGridLines.Upper or GanttGridLines.Both)
        {
            AddBoundaries(builder, 510, "mussel-gantt-grid-upper", TimeScale.Upper(band), first, last, top, bottom);
        }

        var rows = new StringBuilder();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            rows.Append('M').Append(Svg.Number(left)).Append(' ').Append(Svg.Number(RowTop(index) + RowSpan(index))).Append('H').Append(Svg.Number(right));
        }

        builder.OpenElement(520, "path");
        builder.AddAttribute(521, "class", "mussel-gantt-grid-rows");
        builder.AddAttribute(522, "d", rows.ToString());
        builder.CloseElement();
    }

    private void AddMarkers(RenderTreeBuilder builder, DateOnly first, DateOnly last, double top, double bottom)
    {
        if ((Markers is not { Count: > 0 } markers) || (bottom <= top))
        {
            return;
        }

        builder.OpenElement(600, "g");
        builder.AddAttribute(601, "class", "mussel-gantt-markers");
        foreach (var marker in markers)
        {
            if (!Geometry.MarkerShown(marker, first, last))
            {
                continue;
            }

            if (marker.Finish is { } finish)
            {
                var start = Place.Start(marker.Start);
                var end = Place.Finish(marker.Start, finish);
                builder.OpenElement(602, "rect");
                builder.AddAttribute(603, "class", "mussel-gantt-period");
                builder.AddAttribute(604, "style", Geometry.MarkerStyle(marker));
                builder.AddAttribute(605, "x", Svg.Number(start));
                builder.AddAttribute(606, "y", Svg.Number(top));
                builder.AddAttribute(607, "width", Svg.Number(end - start));
                builder.AddAttribute(608, "height", Svg.Number(bottom - top));
                builder.CloseElement();
                builder.OpenElement(609, "path");
                builder.AddAttribute(610, "class", "mussel-gantt-period-edge");
                builder.AddAttribute(611, "d", $"M{Svg.Number(start)} {Svg.Number(top)}V{Svg.Number(bottom)}M{Svg.Number(end)} {Svg.Number(top)}V{Svg.Number(bottom)}");
                builder.CloseElement();
            }
            else
            {
                var x = Svg.Number(Place.Point(marker.Start));
                builder.OpenElement(612, "line");
                builder.AddAttribute(613, "class", "mussel-gantt-marker-line");
                builder.AddAttribute(614, "style", Geometry.MarkerStyle(marker));
                builder.AddAttribute(615, "x1", x);
                builder.AddAttribute(616, "x2", x);
                builder.AddAttribute(617, "y1", Svg.Number(top));
                builder.AddAttribute(618, "y2", Svg.Number(bottom));
                builder.CloseElement();
            }
        }

        builder.CloseElement();
    }

    private void AddBoundaries(RenderTreeBuilder builder, int sequence, string classes, TimeUnit unit, DateOnly first, DateOnly last, double top, double bottom)
    {
        var path = new StringBuilder();
        foreach (var (start, _) in TimeScale.TimeCells(unit, first, last, FirstDayOfWeek))
        {
            if (Dates.Day(start) >= first)
            {
                path.Append('M').Append(Svg.Number(Axis.X(start))).Append(' ').Append(Svg.Number(top)).Append('V').Append(Svg.Number(bottom));
            }
        }

        builder.OpenElement(sequence, "path");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "d", path.ToString());
        builder.CloseElement();
    }

    private void AddLinks(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        var key = (layout, Axis, RowHeight, SingleDayBars, barHeight);
        if (!Equals(key, linksKey))
        {
            linksKey = key;
            links = new LinkData?[layout.SpanCount];
        }

        foreach (var index in layout.SpansCrossing(frame.FirstRow))
        {
            if (LinkAt(index, left, right) is { } item)
            {
                GanttLinkBlock.Add(builder, item, frame.Arrows, frame.Path, frame.Critical);
            }
        }

        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var first = block * BlockSize;
            var (start, end) = layout.SpansStartingIn(first, first + BlockSize - 1);
            var items = new List<LinkItem>(end - start);
            for (var index = start; index < end; index++)
            {
                if (LinkAt(index, left, right) is { } item)
                {
                    items.Add(item);
                }
            }

            builder.OpenComponent<GanttLinkBlock>(1);
            builder.SetKey(block);
            builder.AddComponentParameter(2, nameof(GanttLinkBlock.Links), items);
            builder.AddComponentParameter(3, nameof(GanttLinkBlock.Markers), frame.Arrows);
            builder.AddComponentParameter(4, nameof(GanttLinkBlock.Path), frame.Path);
            builder.AddComponentParameter(5, nameof(GanttLinkBlock.Critical), frame.Critical);
            builder.CloseComponent();
        }
    }

    private LinkItem? LinkAt(int index, double left, double right)
    {
        var dependency = layout.SpanAt(index);
        var link = links[index] ??= CreateLink(dependency);
        return (link.High + Geometry.LineOut < left) || (link.Low - Geometry.LineOut > right) ? null : new LinkItem(dependency, link);
    }

    private LinkData CreateLink(GanttDependency dependency)
    {
        var half = RowHeight / 2.0;
        var from = snapshot.RowOf(dependency.PredecessorId);
        var to = snapshot.RowOf(dependency.SuccessorId);
        var exitRight = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.FinishToFinish;
        var enterLeft = dependency.Type is GanttDependencyType.FinishToStart or GanttDependencyType.StartToStart;
        var x1 = EndX(from, exitRight);
        var x2 = EndX(to, !enterLeft);
        var y1 = RowTop(layout.AnchorOf(from)) + half;
        var y2 = RowTop(layout.AnchorOf(to)) + half;
        return new LinkData(Math.Min(x1, x2), Math.Max(x1, x2), Geometry.Route(x1, y1, exitRight, x2, y2, enterLeft, RowHeight), snapshot.IsViolated(dependency.Key));
    }

    private double EndX(int row, bool right)
    {
        var task = snapshot.Tasks[row];
        if (IsMark(snapshot, task, row))
        {
            var center = Place.Point(task);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            return right ? center + half : center - half;
        }

        return right ? Place.Finish(task.Start, task.Finish) : Place.Start(task.Start);
    }

    private static (double Left, double Right) Reach(BarRowData data)
    {
        var left = Math.Min(data.Left, (data.DeadlineX - Geometry.DeadlineHalf) ?? data.Left);
        var right = Math.Max(Math.Max(data.Right, data.SlackEnd ?? data.Right), (data.DeadlineX + Geometry.DeadlineHalf) ?? data.Right);
        if (data.ConstraintX is { } constraint)
        {
            left = Math.Min(left, constraint - Geometry.ConstraintTick);
            right = Math.Max(right, constraint + Geometry.ConstraintTick);
        }

        return (left, right);
    }

    private bool IsMark(GanttSnapshot source, GanttTask task, int row) =>
        (source.SizeAt(row) == 1) && ((task.Kind == GanttTaskKind.Milestone) || (!SingleDayBars && Place.SameSlot(task.Start, task.Finish)));

    private void AddBars(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var first = block * BlockSize;
            var last = Math.Min(frame.LastRow, first + BlockSize - 1);
            var items = new List<BarBlockItem>(last - first + 1);
            for (var index = first; index <= last; index++)
            {
                var data = RowBar(layout[index]);
                if ((data is not null) && (Reach(data).Right >= left) && (Reach(data).Left <= right))
                {
                    items.Add(new BarBlockItem(data, index, KeyOf(index), RowTop(index), 0, 0));
                }
                else if (data is null)
                {
                    AddStackedBars(items, index, left, right);
                }
            }

            builder.OpenComponent<GanttBarBlock>(700);
            builder.SetKey(block);
            builder.AddComponentParameter(701, nameof(GanttBarBlock.Bars), items);
            builder.AddComponentParameter(702, nameof(GanttBarBlock.RowHeight), RowHeight);
            builder.AddComponentParameter(703, nameof(GanttBarBlock.Hatch), frame.Hatch);
            builder.AddComponentParameter(704, nameof(GanttBarBlock.Path), frame.Path);
            builder.CloseComponent();
        }
    }

    private void AddStackedBars(List<BarBlockItem> items, int index, double left, double right)
    {
        var lanes = layout.LanesAt(index);
        if (lanes.Count == 0)
        {
            return;
        }

        var resourceId = ResourceIdAt(index);
        for (var i = 0; i < lanes.Count; i++)
        {
            var (row, lane) = lanes[i];
            var data = BarRow(row);
            if ((Reach(data).Right >= left) && (Reach(data).Left <= right))
            {
                items.Add(new BarBlockItem(data, index, (resourceId, data.Id), RowTop(index) + (lane * RowHeight), lane, i + 1));
            }
        }
    }

    private void AddOrigins(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        var items = new List<BarBlockItem>();
        for (var index = frame.FirstRow; index <= frame.LastRow; index++)
        {
            if ((layout[index] >= 0) && (BarRow(layout[index]) is { Origin: { } origin }) && (origin.Right >= left) && (origin.Left <= right))
            {
                items.Add(new BarBlockItem(origin, index, KeyOf(index), RowTop(index), 0, 0));
            }

            var lanes = layout.LanesAt(index);
            for (var i = 0; i < lanes.Count; i++)
            {
                var (row, lane) = lanes[i];
                var data = BarRow(row);
                if ((data.Origin is { } stacked) && (stacked.Right >= left) && (stacked.Left <= right))
                {
                    items.Add(new BarBlockItem(stacked, index, (ResourceIdAt(index), data.Id), RowTop(index) + (lane * RowHeight), lane, i + 1));
                }
            }
        }

        builder.OpenComponent<GanttBarBlock>(830);
        builder.AddComponentParameter(831, nameof(GanttBarBlock.Bars), items);
        builder.AddComponentParameter(832, nameof(GanttBarBlock.RowHeight), RowHeight);
        builder.AddComponentParameter(833, nameof(GanttBarBlock.Hatch), frame.Hatch);
        builder.CloseComponent();
    }

    private void AddBaselines(RenderTreeBuilder builder, ChartFrame frame, double left, double right)
    {
        for (var block = frame.FirstRow / BlockSize; block <= frame.LastRow / BlockSize; block++)
        {
            var first = block * BlockSize;
            var last = Math.Min(frame.LastRow, first + BlockSize - 1);
            var items = new List<BaselineItem>();
            for (var index = first; index <= last; index++)
            {
                var row = layout[index];
                if (row >= 0)
                {
                    AddBaseline(items, frame, row, index, KeyOf(index), RowTop(index), left, right);
                    continue;
                }

                foreach (var (stacked, lane) in layout.LanesAt(index))
                {
                    AddBaseline(items, frame, stacked, index, (ResourceIdAt(index), snapshot.Tasks[stacked].Id), RowTop(index) + (lane * RowHeight), left, right);
                }
            }

            builder.OpenComponent<GanttBaselineBlock>(810);
            builder.SetKey(block);
            builder.AddComponentParameter(811, nameof(GanttBaselineBlock.Items), items);
            builder.AddComponentParameter(812, nameof(GanttBaselineBlock.RowHeight), RowHeight);
            builder.CloseComponent();
        }
    }

    private void AddBaseline(List<BaselineItem> items, ChartFrame frame, int row, int index, object key, int top, double left, double right)
    {
        if ((BarRow(row) is not { BaseLeft: { } baseLeft } data) || (data.BaseRight < left) || (baseLeft > right))
        {
            return;
        }

        var dimmed = (frame.Path is not null) && !frame.Path.Keeps(data.Id);
        items.Add(new BaselineItem(data.Id, index, baseLeft, data.BaseRight, data.BaseMark, data.Shape != BarShape.Bar, dimmed, data.Classes, key, top));
    }

    private BarRowData? RowBar(int row) => row switch
    {
        >= 0 => BarRow(row),
        RowLayout.TotalRow => TotalBar(),
        _ => null
    };

    private BarRowData? TotalBar()
    {
        if ((snapshot.Start is not { } start) || (snapshot.Finish is not { } finish))
        {
            return null;
        }

        if (totalBar is not null)
        {
            return totalBar;
        }

        var place = Place;
        var x1 = place.Start(start);
        var x2 = place.Finish(start, finish);
        var progress = snapshot.Progress;
        var name = Gantt.EffectiveOptions.TotalRowName(uiCulture);
        var raw = progressAsOf is { } asOf ? snapshot.GetScheduleStatus(asOf) : null;
        var status = ScheduleOf(raw);
        var data = new BarRowData(string.Empty, BarShape.Bar, x1, x2, Geometry.DoneRight(snapshot.Work, start, progress, snapshot.Work.Days(start, finish), x1, x2, place))
        {
            Group = true,
            Progress = progress,
            Label = BarLabel(progress, string.Empty, name),
            LabelX = x2 + LabelGap,
            Tooltip = LateLine(status) is { } late ? name + "\n" + late : name,
            StartDay = place.StartValue(start),
            FinishDay = place.FinishValue(start, finish),
            Classes = TaskClasses.Join(null, progress, raw?.State, false)
        };
        data = Scheduled(data, status);
        totalBar = (previousTotalBar is { } previous) && previous.Equals(data) ? previous : data;
        previousTotalBar = totalBar;
        return totalBar;
    }

    private BarRowData BarRow(int row)
    {
        var task = snapshot.Tasks[row];
        if (barRows.TryGetValue(task.Id, out var cached))
        {
            return cached;
        }

        var group = snapshot.SizeAt(row) > 1;
        var duration = snapshot.DurationAt(row);
        var violations = group ? [] : snapshot.GetTaskViolations(task.Id);
        var status = ScheduleOf(progressAsOf is { } asOf ? snapshot.ScheduleAt(row, asOf) : null);
        var color = colors.TryGetValue(task.Id, out var resolved) ? ColorValue(resolved) : null;
        var resources = TextFormats.Resources(snapshot, task, language);
        var label = BarLabel(task.Progress, resources, task.Name);
        var place = Place;
        BarRowData data;
        if (IsMark(snapshot, task, row))
        {
            var center = place.Point(task);
            var half = Geometry.MarkHalf(RowHeight, barHeight);
            var shape = task.Kind == GanttTaskKind.Milestone ? BarShape.Diamond : BarShape.Dot;
            data = new BarRowData(task.Id, shape, center - half, center + half, center - half)
            {
                Filled = task.Progress >= 100,
                LabelX = center + half + LabelGap,
                Times = (place.Hourly || (shape == BarShape.Diamond)) ? null : DayTimes(snapshot.WorkAt(row), task)
            };
        }
        else
        {
            var x1 = place.Start(task.Start);
            var x2 = place.Finish(task.Start, task.Finish);
            data = new BarRowData(task.Id, BarShape.Bar, x1, x2, Geometry.DoneRight(snapshot.WorkAt(row), task, duration, x1, x2, place))
            {
                LabelX = x2 + LabelGap,
                Times = place.Hourly ? null : DayTimes(snapshot.WorkAt(row), task)
            };
        }

        var critical = ShownCriticalPath();
        var slack = critical?.Path.GetSlack(task.Id);
        var compared = ShownBaseline();
        if (compared?.GetBaseline(task.Id) is { } baseline)
        {
            if (baseline.Kind == GanttTaskKind.Milestone)
            {
                var center = place.Point(baseline.Start, true);
                data = data with { BaseLeft = center - BaseMarkHalf, BaseRight = center + BaseMarkHalf, BaseMark = true };
            }
            else
            {
                data = data with { BaseLeft = place.Start(baseline.Start), BaseRight = place.Finish(baseline.Start, baseline.Finish) };
            }
        }

        if (task.Deadline is { } deadline)
        {
            data = data with { DeadlineX = place.End(deadline), DeadlineMissed = snapshot.WorkAt(row).Compare(task.Finish, deadline) > 0 };
        }

        if (!group && (task.Constraint is { } constraint))
        {
            data = data with
            {
                ConstraintX = ConstraintRules.EndOf(constraint.Type) == GanttTaskEnd.Start ? place.Start(constraint.Date, task.Kind == GanttTaskKind.Milestone) : place.End(constraint.Date),
                ConstraintSide = constraint.Type switch
                {
                    GanttConstraintType.StartNoEarlierThan or GanttConstraintType.FinishNoEarlierThan => ConstraintSide.Lower,
                    GanttConstraintType.StartNoLaterThan or GanttConstraintType.FinishNoLaterThan => ConstraintSide.Upper,
                    _ => ConstraintSide.Fixed
                },
                ConstraintBad = violations.Any(static x => x.Constraint is not null)
            };
        }

        data = data with
        {
            Group = group,
            Manual = task.Mode == GanttTaskMode.Manual,
            Violated = !violations.IsEmpty,
            Progress = task.Progress,
            Color = color,
            Label = label,
            Tooltip = TooltipText?.Invoke(task) ?? Tooltip(task, row, duration, resources, violations, status, slack, compared),
            StartDay = place.StartValue(task),
            FinishDay = place.FinishValue(task),
            Calendar = group ? null : CalendarKey(snapshot.WorkAt(row)),
            Permissions = PermissionsOf(task),
            Critical = critical?.Contains(task.Id) ?? false,
            SlackEnd = !group && (slack > 0) && (critical?.Path.GetLateFinish(task.Id) is { } late) ? place.End(late) : null,
            Classes = ClassesOf(task, row)
        };
        return Remember(task.Id, Tentative(task, Scheduled(data, status)));
    }

    private static string? DayTimes(WorkCalendar work, GanttTask task)
    {
        var first = Dates.StartDay(task).ToDateTime(TimeOnly.MinValue);
        var last = Dates.Add(Dates.FinishDay(task).ToDateTime(TimeOnly.MinValue), TimeSpan.FromDays(1));
        return (Math.Abs(work.Days(task.Start) - work.Days(first)) < 1e-9) && (Math.Abs(work.Days(task.Finish) - work.Days(last)) < 1e-9)
            ? null
            : String.Create(CultureInfo.InvariantCulture, $"{TimePlace.Minutes(task.Start)} {TimePlace.Minutes(task.Finish)}");
    }

    private GanttScheduleStatus? ScheduleOf(GanttScheduleStatus? status) => ShowLateTasks || ShowProgressLine ? status : null;

    private string? LateLine(GanttScheduleStatus? status) =>
        ShowLateTasks && (status is { State: GanttScheduleState.Late }) ? Gantt.EffectiveOptions.LateText(status, language, uiCulture) : null;

    private BarRowData Scheduled(BarRowData data, GanttScheduleStatus? status)
    {
        if ((status is null) || (progressAsOf is not { } asOf))
        {
            return data;
        }

        var point = data.Shape switch
        {
            BarShape.Bar => data.Done,
            BarShape.Dot => data.Left + ((data.Right - data.Left) * data.Progress / 100.0),
            _ => (data.Left + data.Right) / 2
        };
        double? end = ShowLateTasks && (status.State == GanttScheduleState.Late) ? Math.Clamp(Place.End(asOf), point, data.Right) : null;
        return data with
        {
            Schedule = ShowProgressLine ? status.State : GanttScheduleState.OnSchedule,
            Point = point,
            LateEnd = end
        };
    }

    private BarRowData Remember(string id, BarRowData data)
    {
        if (previousBarRows.TryGetValue(id, out var last) && last.Equals(data))
        {
            data = last;
        }

        barRows[id] = data;
        return data;
    }

    private string BarLabel(int progress, string resources, string name)
    {
        var builder = new StringBuilder();
        if ((BarLabels & GanttBarLabels.Progress) != 0)
        {
            builder.Append(progress >= 100 ? "✓" : progress.ToString(CultureInfo.InvariantCulture) + "%");
        }

        if (((BarLabels & GanttBarLabels.Resources) != 0) && (resources.Length > 0))
        {
            Separate(builder).Append(resources);
        }

        if (((BarLabels & GanttBarLabels.Name) != 0) && (name.Length > 0))
        {
            Separate(builder).Append(name);
        }

        return builder.ToString();

        static StringBuilder Separate(StringBuilder text) => text.Length > 0 ? text.Append(' ') : text;
    }

    private string Tooltip(GanttTask task, int row, double duration, string resources, ImmutableArray<GanttViolation> violations, GanttScheduleStatus? status, double? slack, GanttBaselineComparison? compared)
    {
        var builder = new StringBuilder(task.Name);
        builder.Append('\n').Append(DateTimeText(task.Start, task.Kind == GanttTaskKind.Milestone)).Append(" – ").Append(DateTimeText(task.Finish, true));
        builder.Append('\n').Append(durationLabel).Append(": ").Append(DurationText(duration, snapshot.WorkAt(row).WorkingTime(task.Start, task.Finish)));
        builder.Append('\n').Append(progressLabel).Append(": ").Append(task.Progress.ToString(CultureInfo.InvariantCulture)).Append('%');
        if (resources.Length > 0)
        {
            builder.Append('\n').Append(resourcesLabel).Append(": ").Append(resources);
        }

        if ((task.CalendarId is { } calendarId) && !String.Equals(calendarId, snapshot.Calendar.Id, StringComparison.Ordinal) && (CalendarText(snapshot, task) is { Length: > 0 } calendar))
        {
            builder.Append('\n').Append(calendarLabel).Append(": ").Append(calendar);
        }

        foreach (var violation in violations)
        {
            builder.Append('\n').Append(ViolationText(violation));
        }

        if (LateLine(status) is { } late)
        {
            builder.Append('\n').Append(late);
        }

        if (slack is { } days)
        {
            builder.Append('\n').Append(slackLabel).Append(": ").Append(DurationText(days));
        }

        if ((compared?.GetBaseline(task.Id) is { } baseline) && (compared.GetVariance(task.Id) is { } variance))
        {
            builder.Append('\n').Append(TextFormats.Fill(baselineFormat, DateTimeText(baseline.Start, baseline.Kind == GanttTaskKind.Milestone), DateTimeText(baseline.Finish, true), TextFormats.Variance(variance.Finish, language)));
        }

        if (task.Deadline is { } deadline)
        {
            builder.Append('\n').Append(deadlineLabel).Append(": ").Append(MissedText(task) ?? DateTimeText(deadline, true));
        }

        if ((task.Constraint is { } constraint) && !snapshot.HasChildren(task.Id))
        {
            builder.Append('\n').Append(Gantt.EffectiveOptions.ConstraintTypeName(constraint.Type, uiCulture)).Append(": ").Append(DateTimeText(constraint.Date, ConstraintRules.AtFinish(constraint.Type, task.Kind == GanttTaskKind.Milestone)));
        }

        return builder.ToString();
    }

    private readonly record struct ChartFrame(int FirstDay, int LastDay, int FirstRow, int LastRow, double Height, LinkMarkers Arrows, string Hatch, TaskPathView? Path, CriticalPathView? Critical);
}
