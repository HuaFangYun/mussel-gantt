namespace MusselGantt;

using System.Globalization;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

using MusselGantt.Internal;

public sealed partial class MusselGanttView
{
    private const long MaxExportSize = 1L << 30;

    private const double MaxExportWidth = 1_000_000;

    private const int MaxExportCells = 100_000;

    private const double ExportPadding = 4;

    private const double ExportIndent = 16;

    private const double MeterWidth = 36;

    private readonly List<ExportFrame> exportFrames = [];

    private readonly List<TaskCompletionSource> exportRenders = [];

    private int exportCount;

    private bool exportRendered;

    private RenderFragment ExportViews => builder =>
    {
        foreach (var frame in exportFrames)
        {
            builder.OpenElement(0, "div");
            builder.SetKey(frame.Id);
            builder.AddAttribute(1, "class", "mussel-gantt-export");
            builder.AddAttribute(2, "aria-hidden", "true");
            builder.AddAttribute(3, "data-export", frame.Id);
            AddExport(builder, frame);
            builder.CloseElement();
        }
    };

    private int ExportRows => layout.Count - ((layout.Count > 0) && (layout[^1] == RowLayout.EmptyRow) ? 1 : 0);

    public Task<GanttExportResult> ExportSvgAsync(GanttSvgExportOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new GanttSvgExportOptions();
        return ExportAsync(
            options.IncludeTable,
            options.Range,
            new ScriptExportOptions { Format = "svg", Background = options.Background == GanttExportBackground.Theme, Fonts = options.EmbedFonts },
            cancellationToken);
    }

    public Task<GanttExportResult> ExportImageAsync(GanttImageExportOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new GanttImageExportOptions();
        var jpeg = options.Format == GanttImageFormat.Jpeg;
        return ExportAsync(
            options.IncludeTable,
            options.Range,
            new ScriptExportOptions
            {
                Format = jpeg ? "jpeg" : "png",
                Background = jpeg || (options.Background == GanttExportBackground.Theme),
                Fonts = true,
                Scale = Double.IsFinite(options.Scale) && (options.Scale > 0) ? options.Scale : GanttImageExportOptions.DefaultScale,
                Quality = (options.Quality >= 0) && (options.Quality <= 1) ? options.Quality : GanttImageExportOptions.DefaultQuality
            },
            cancellationToken);
    }

    private async Task<GanttExportResult> ExportAsync(bool includeTable, GanttExportRange range, ScriptExportOptions options, CancellationToken cancellationToken)
    {
        var current = controller ?? throw new InvalidOperationException(IsDisposed ? "The view is disposed." : "The view is not shown yet.");
        var (first, last) = range == GanttExportRange.Visible ? await VisibleDaysAsync(current, cancellationToken).ConfigureAwait(true) : TaskDays();
        if (IsDisposed || (ExportRows <= 0) || (last < first))
        {
            return new GanttExportResult(null, null);
        }

        if (ExportTooLarge(includeTable, first, last))
        {
            return new GanttExportResult(null, Gantt.EffectiveOptions.Localize(new GanttReason(GanttReasonKind.TooLarge)));
        }

        var frame = new ExportFrame(++exportCount, includeTable, first, last);
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        exportFrames.Add(frame);
        exportRenders.Add(rendered);
        exportRendered = false;
        StateHasChanged();
        try
        {
            await rendered.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
            if (IsDisposed)
            {
                return new GanttExportResult(null, null);
            }

            var json = await current.InvokeAsync<string>("exportGantt", cancellationToken, ScriptJson.ToElement(options with { Frame = frame.Id })).ConfigureAwait(true);
            if (IsDisposed)
            {
                return new GanttExportResult(null, null);
            }

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("tooLarge").GetBoolean())
            {
                return new GanttExportResult(null, Gantt.EffectiveOptions.Localize(new GanttReason(GanttReasonKind.TooLarge)));
            }

            if (root.GetProperty("empty").GetBoolean())
            {
                return new GanttExportResult(null, null);
            }

            var reference = await current.InvokeAsync<IJSStreamReference>("takeExport", cancellationToken, root.GetProperty("id").GetInt32()).ConfigureAwait(true);
            await using (reference.ConfigureAwait(true))
            {
                if (IsDisposed)
                {
                    return new GanttExportResult(null, null);
                }

                var source = await reference.OpenReadStreamAsync(MaxExportSize, cancellationToken).ConfigureAwait(true);
                await using (source.ConfigureAwait(true))
                {
                    var content = new MemoryStream();
                    await source.CopyToAsync(content, cancellationToken).ConfigureAwait(true);
                    content.Position = 0;
                    return new GanttExportResult(content, null);
                }
            }
        }
        catch (JSDisconnectedException)
        {
            return new GanttExportResult(null, null);
        }
        catch (Exception ex) when (IsDisposed && (ex is ObjectDisposedException or JSException))
        {
            return new GanttExportResult(null, null);
        }
        finally
        {
            exportFrames.Remove(frame);
            exportRenders.Remove(rendered);
            if (!IsDisposed)
            {
                StateHasChanged();
            }
        }
    }

    private static async Task<(int First, int Last)> VisibleDaysAsync(IJSObjectReference current, CancellationToken cancellationToken)
    {
        try
        {
            var days = await current.InvokeAsync<int[]>("visibleDays", cancellationToken).ConfigureAwait(true);
            return days is [var first, var last] ? (first, last) : (0, -1);
        }
        catch (JSDisconnectedException)
        {
            return (0, -1);
        }
    }

    private (int First, int Last) TaskDays()
    {
        if ((snapshot.Start is not { } start) || (snapshot.Finish is not { } finish))
        {
            return (0, -1);
        }

        var left = Place.Start(start);
        var right = Place.Finish(start, finish);
        void Take(BarRowData data)
        {
            if (data.Label.Length > 0)
            {
                right = Math.Max(right, data.LabelX + TimeScale.TextWidth(data.Label, textSize));
            }

            if (data.BaseLeft is { } baseLeft)
            {
                left = Math.Min(left, baseLeft);
                right = Math.Max(right, data.BaseRight);
            }

            var (reachLeft, reachRight) = Reach(data);
            left = Math.Min(left, reachLeft);
            right = Math.Max(right, reachRight);
        }

        for (var index = 0; index < ExportRows; index++)
        {
            var row = layout[index];
            if ((row == RowLayout.TotalRow) && (TotalBar() is { } total))
            {
                Take(total);
            }
            else if (row >= 0)
            {
                Take(BarRow(row));
            }

            foreach (var (stacked, _) in layout.LanesAt(index))
            {
                Take(BarRow(stacked));
            }
        }

        return (Math.Max(0, (int)Math.Floor(left / Axis.DayWidth) - 1), Math.Min(Axis.DayCount - 1, (int)Math.Ceiling(right / Axis.DayWidth)));
    }

    private bool ExportTooLarge(bool includeTable, int firstDay, int lastDay)
    {
        var first = Axis.DateAt(firstDay);
        var last = Axis.DateAt(lastDay);
        var width = Axis.XEnd(last) - Axis.X(first);
        if (includeTable)
        {
            foreach (var column in viewColumns.Shown)
            {
                width += column.Width;
            }
        }

        if (width > MaxExportWidth)
        {
            return true;
        }

        var loadRows = 0;
        var calendarRows = 0;
        for (var index = 0; index < ExportRows; index++)
        {
            var row = layout[index];
            if (row == RowLayout.ResourceRow)
            {
                loadRows++;
            }
            else if (RowCalendarAt(row) is not null)
            {
                calendarRows++;
            }
        }

        var lower = ExportCells(TimeScale.Lower(band), first, last);
        var header = ExportCells(TimeScale.Upper(band), first, last) + lower;
        var cells = header + (lower * loadRows);
        if (Axis.DayWidth >= RowCalendarDayWidth)
        {
            cells += (lastDay - firstDay + 1L) * calendarRows;
        }

        return (cells > MaxExportCells) && (CountExportCells(header, first, last) > MaxExportCells);
    }

    private long CountExportCells(long cells, DateOnly first, DateOnly last)
    {
        var project = snapshot.Work;
        var hours = GanttOffDaysView.ShowsHours(Axis, Hourly);
        var calendars = Axis.DayWidth >= RowCalendarDayWidth;
        PrepareLoads();
        for (var index = 0; (index < ExportRows) && (cells <= MaxExportCells); index++)
        {
            var row = layout[index];
            if (row == RowLayout.ResourceRow)
            {
                var resource = snapshot.Resources[layout.ResourceAt(index)];
                var mark = LoadMarked(index, resource);
                foreach (var (start, end) in TimeScale.TimeCells(TimeScale.Lower(band), first, last, FirstDayOfWeek))
                {
                    if (LoadDrawn(LoadOf(resource.Id, start, end ?? DateTime.MaxValue), mark) && (++cells > MaxExportCells))
                    {
                        break;
                    }
                }
            }
            else if (calendars && (RowCalendarAt(row) is { } work))
            {
                for (var date = first; date <= last; date = date.AddDays(1))
                {
                    if ((RowCalendarDiffers(project, work, date, hours) && (++cells > MaxExportCells)) || (date == DateOnly.MaxValue))
                    {
                        break;
                    }
                }
            }
        }

        return cells;
    }

    private long ExportCells(TimeUnit unit, DateOnly first, DateOnly last) => TimeScale.TimeCells(unit, first, last, FirstDayOfWeek).Take(MaxExportCells + 1).LongCount();

    private void CompleteExportRender()
    {
        if (!exportRendered)
        {
            return;
        }

        exportRendered = false;
        foreach (var rendered in exportRenders)
        {
            rendered.TrySetResult();
        }
    }

    private void AddExport(RenderTreeBuilder builder, ExportFrame frame)
    {
        var rows = ExportRows;
        var shown = frame.IncludeTable ? viewColumns.Shown : [];
        var columnsWidth = 0d;
        foreach (var column in shown)
        {
            columnsWidth += column.Width;
        }

        var left = Axis.X(Axis.DateAt(frame.FirstDay));
        var width = Axis.XEnd(Axis.DateAt(frame.LastDay)) - left;
        var head = HeadHeight;
        var body = layout.Top(rows) * (double)RowHeight;
        var total = columnsWidth + width;
        var id = $"mussel-gantt-export-{viewId}-{frame.Id.ToString(CultureInfo.InvariantCulture)}";
        builder.OpenElement(10, "svg");
        builder.AddAttribute(11, "width", Svg.Number(total));
        builder.AddAttribute(12, "height", Svg.Number(head + body));
        builder.AddAttribute(13, "viewBox", $"0 0 {Svg.Number(total)} {Svg.Number(head + body)}");
        var critical = ShownCriticalPath();
        var arrows = new LinkMarkers(kind => kind.Length == 0 ? $"{id}-arrow" : $"{id}-arrow-{kind}", false, critical is not null);
        AddDefs(builder, arrows);
        builder.OpenElement(14, "rect");
        builder.AddAttribute(15, "class", "mussel-gantt-export-head");
        builder.AddAttribute(16, "width", Svg.Number(total));
        builder.AddAttribute(17, "height", Svg.Number(head));
        builder.CloseElement();
        if (shown.Count > 0)
        {
            AddExportTable(builder, id, shown, rows, head, body, frame);
        }

        builder.OpenElement(20, "svg");
        builder.AddAttribute(21, "x", Svg.Number(columnsWidth));
        builder.AddAttribute(22, "width", Svg.Number(width));
        builder.AddAttribute(23, "height", Svg.Number(head));
        builder.AddAttribute(24, "viewBox", $"{Svg.Number(left)} 0 {Svg.Number(width)} {Svg.Number(head)}");
        builder.OpenComponent<GanttScaleView>(25);
        builder.AddComponentParameter(26, nameof(GanttScaleView.Axis), Axis);
        builder.AddComponentParameter(37, nameof(GanttScaleView.Hourly), Hourly);
        builder.AddComponentParameter(27, nameof(GanttScaleView.FirstDay), frame.FirstDay);
        builder.AddComponentParameter(28, nameof(GanttScaleView.LastDay), frame.LastDay);
        builder.AddComponentParameter(29, nameof(GanttScaleView.Language), language);
        builder.AddComponentParameter(30, nameof(GanttScaleView.Work), snapshot.Work);
        builder.AddComponentParameter(31, nameof(GanttScaleView.StatusDate), snapshot.StatusDate);
        builder.AddComponentParameter(32, nameof(GanttScaleView.WeekStart), FirstDayOfWeek);
        builder.AddComponentParameter(33, nameof(GanttScaleView.RowHeight), RowHeight);
        builder.AddComponentParameter(34, nameof(GanttScaleView.PinLabels), true);
        builder.AddComponentParameter(35, nameof(GanttScaleView.TextSize), textSize);
        builder.AddComponentParameter(36, nameof(GanttScaleView.Markers), Markers);
        builder.CloseComponent();
        builder.CloseElement();
        builder.OpenElement(40, "svg");
        builder.AddAttribute(41, "class", "mussel-gantt-chart");
        builder.AddAttribute(42, "x", Svg.Number(columnsWidth));
        builder.AddAttribute(43, "y", Svg.Number(head));
        builder.AddAttribute(44, "width", Svg.Number(width));
        builder.AddAttribute(45, "height", Svg.Number(body));
        builder.AddAttribute(46, "viewBox", $"{Svg.Number(left)} 0 {Svg.Number(width)} {Svg.Number(body)}");
        AddChart(builder, new ChartFrame(frame.FirstDay, frame.LastDay, 0, rows - 1, body, arrows, $"{id}-hatch-", null, critical));
        builder.CloseElement();
        var frameLines = new StringBuilder();
        frameLines.Append("M0 ").Append(Svg.Number(head)).Append('H').Append(Svg.Number(total));
        if (shown.Count > 0)
        {
            frameLines.Append('M').Append(Svg.Number(columnsWidth)).Append(" 0V").Append(Svg.Number(head + body));
        }

        builder.OpenElement(50, "path");
        builder.AddAttribute(51, "class", "mussel-gantt-export-frame");
        builder.AddAttribute(52, "d", frameLines.ToString());
        builder.CloseElement();
        builder.CloseElement();
    }

    private void AddExportTable(RenderTreeBuilder builder, string id, IReadOnlyList<GanttColumn> shown, int rows, double head, double body, ExportFrame frame)
    {
        var lefts = new double[shown.Count + 1];
        for (var i = 0; i < shown.Count; i++)
        {
            lefts[i + 1] = lefts[i] + shown[i].Width;
        }

        var columnsWidth = lefts[^1];
        var height = head + body;
        builder.OpenElement(100, "defs");
        for (var i = 0; i < shown.Count; i++)
        {
            builder.OpenElement(101, "clipPath");
            builder.AddAttribute(102, "id", $"{id}-c{i.ToString(CultureInfo.InvariantCulture)}");
            builder.OpenElement(103, "rect");
            builder.AddAttribute(104, "x", Svg.Number(lefts[i]));
            builder.AddAttribute(105, "width", Svg.Number(Math.Max(0, shown[i].Width - ExportPadding)));
            builder.AddAttribute(106, "height", Svg.Number(height));
            builder.CloseElement();
            builder.CloseElement();
        }

        builder.CloseElement();
        for (var index = 0; index < rows; index++)
        {
            var data = TableRow(index);
            var top = Svg.Number(head + RowTop(index));
            if (data.Group || (data.Kind == RowKind.Total))
            {
                builder.OpenElement(110, "rect");
                builder.AddAttribute(111, "class", "mussel-gantt-band");
                builder.AddAttribute(112, "y", top);
                builder.AddAttribute(113, "width", Svg.Number(columnsWidth));
                builder.AddAttribute(114, "height", RowSpan(index));
                if ((data.Kind is RowKind.Task or RowKind.Resource) && (data.Color is { } color))
                {
                    builder.AddAttribute(115, "style", $"--mussel-gantt-c:{color}");
                }

                builder.CloseElement();
            }

            if (data.Classes.Length > 0)
            {
                builder.OpenElement(140, "rect");
                builder.AddAttribute(141, "class", "mussel-gantt-export-fill " + data.Classes);
                builder.AddAttribute(142, "y", top);
                builder.AddAttribute(143, "width", Svg.Number(columnsWidth));
                builder.AddAttribute(144, "height", RowSpan(index));
                builder.CloseElement();
            }
        }

        for (var i = 0; i < shown.Count; i++)
        {
            builder.OpenElement(120, "g");
            builder.AddAttribute(121, "clip-path", $"url(#{id}-c{i.ToString(CultureInfo.InvariantCulture)})");
            AddExportText(builder, 122, "mussel-gantt-export-text mussel-gantt-export-title", lefts[i] + ExportPadding, head / 2, HeaderText(shown[i]));
            for (var index = 0; index < rows; index++)
            {
                var data = TableRow(index);
                builder.OpenElement(127, "g");
                builder.AddAttribute(128, "class", data.Classes.Length > 0 ? "mussel-gantt-export-cell " + data.Classes : "mussel-gantt-export-cell");
                AddExportCell(builder, shown[i], data, lefts[i], lefts[i + 1], head + RowTop(index), frame);
                builder.CloseElement();
            }

            builder.CloseElement();
        }

        var lines = new StringBuilder();
        for (var index = 1; index <= rows; index++)
        {
            lines.Append("M0 ").Append(Svg.Number(head + (layout.Top(index) * RowHeight) - 0.5)).Append('H').Append(Svg.Number(columnsWidth));
        }

        var heads = new StringBuilder();
        if (ShowColumnLines)
        {
            for (var i = 1; i < lefts.Length - 1; i++)
            {
                var x = Svg.Number(lefts[i] - 0.5);
                heads.Append('M').Append(x).Append(" 0V").Append(Svg.Number(head));
                lines.Append('M').Append(x).Append(' ').Append(Svg.Number(head)).Append('V').Append(Svg.Number(height));
            }
        }

        AddExportPath(builder, 130, "mussel-gantt-export-lines", lines.ToString());
        AddExportPath(builder, 133, "mussel-gantt-export-frame", heads.ToString());
        var frozen = viewColumns.FrozenCount;
        if ((frozen > 0) && (frozen < shown.Count))
        {
            AddExportPath(builder, 136, "mussel-gantt-export-frozen", $"M{Svg.Number(lefts[frozen] - 0.5)} 0V{Svg.Number(height)}");
        }
    }

    private void AddExportCell(RenderTreeBuilder builder, GanttColumn column, TableRowData data, double left, double right, double top, ExportFrame frame)
    {
        var middle = top + (RowHeight / 2.0);
        switch (column.Kind)
        {
            case GanttColumnKind.Number:
                AddExportText(builder, 200, "mussel-gantt-export-text mussel-gantt-export-muted mussel-gantt-export-center", (left + right) / 2, middle, data.Number);
                break;
            case GanttColumnKind.Name:
            {
                var indent = left + ExportPadding + (data.Level * ExportIndent);
                if (data.Toggle && (data.Task is { } task))
                {
                    AddExportPath(builder, 203, "mussel-gantt-export-mark", collapsed.Contains(task.Id) ? Toggle(indent, middle, false) : Toggle(indent, middle, true));
                }
                else if (data.Toggle && (data.Kind == RowKind.Resource))
                {
                    AddExportPath(builder, 203, "mussel-gantt-export-mark", Toggle(indent, middle, !collapsedResources.Contains(data.ResourceId!)));
                }

                var classes = data.Group ? "mussel-gantt-export-text mussel-gantt-export-strong" : "mussel-gantt-export-text";
                var over = (data.Kind == RowKind.Resource) && OverallocatedIn(data.ResourceId!, frame.FirstDay, frame.LastDay);
                AddExportText(builder, 206, over ? classes + " mussel-gantt-export-over" : classes, indent + ExportIndent, middle, data.Name);
                break;
            }

            case GanttColumnKind.Duration:
                AddExportText(builder, 209, "mussel-gantt-export-text mussel-gantt-export-end", right - ExportPadding, middle, data.Duration);
                break;
            case GanttColumnKind.Start:
                AddExportDate(builder, data.Start, data.StartIssue is not null, left, middle);
                break;
            case GanttColumnKind.Finish:
                AddExportDate(builder, data.Finish, data.FinishIssue is not null, left, middle);
                break;
            case GanttColumnKind.Predecessors:
                AddExportText(builder, 212, "mussel-gantt-export-text", left + ExportPadding, middle, data.Predecessors);
                break;
            case GanttColumnKind.Resources:
                AddExportText(builder, 215, "mussel-gantt-export-text", left + ExportPadding, middle, data.Resources);
                break;
            case GanttColumnKind.Progress:
                AddExportProgress(builder, data, left, right, middle);
                break;
            case GanttColumnKind.Mode:
                if (data.Manual || data.Asap)
                {
                    builder.OpenElement(218, "path");
                    builder.AddAttribute(219, "class", "mussel-gantt-export-mark");
                    builder.AddAttribute(220, "transform", $"translate({Svg.Number(left + ExportPadding)} {Svg.Number(middle - 7)}) scale(0.875)");
                    builder.AddAttribute(221, "d", data.Manual ? ModeMarks.Pin : ModeMarks.Asap);
                    builder.CloseElement();
                }

                break;
            case GanttColumnKind.Notes:
                AddExportText(builder, 222, "mussel-gantt-export-text", left + ExportPadding, middle, data.Notes);
                break;
            case GanttColumnKind.Slack:
                AddExportText(builder, 225, "mussel-gantt-export-text mussel-gantt-export-end", right - ExportPadding, middle, data.Slack);
                break;
            case GanttColumnKind.BaselineStart:
                AddExportDate(builder, data.BaselineStart, false, left, middle);
                break;
            case GanttColumnKind.BaselineFinish:
                AddExportDate(builder, data.BaselineFinish, false, left, middle);
                break;
            case GanttColumnKind.StartVariance:
                AddExportText(builder, 260, "mussel-gantt-export-text mussel-gantt-export-end", right - ExportPadding, middle, data.StartVariance);
                break;
            case GanttColumnKind.FinishVariance:
                AddExportText(builder, 265, "mussel-gantt-export-text mussel-gantt-export-end", right - ExportPadding, middle, data.FinishVariance);
                break;
            case GanttColumnKind.Deadline:
                AddExportDate(builder, data.Deadline, data.DeadlineIssue is not null, left, middle);
                break;
            case GanttColumnKind.Constraint:
                AddExportText(builder, 270, "mussel-gantt-export-text", left + ExportPadding, middle, data.Constraint);
                break;
            case GanttColumnKind.ConstraintDate:
                AddExportDate(builder, data.ConstraintDate, false, left, middle);
                break;
            case GanttColumnKind.Calendar:
                AddExportText(builder, 275, "mussel-gantt-export-text", left + ExportPadding, middle, data.Calendar);
                break;
            case GanttColumnKind.IgnoreResourceCalendars:
                AddExportText(builder, 280, "mussel-gantt-export-text", left + ExportPadding, middle, data.IgnoreResourceCalendars);
                break;
        }
    }

    private void AddExportDate(RenderTreeBuilder builder, string text, bool issue, double left, double middle)
    {
        var x = left + ExportPadding;
        AddExportText(builder, 230, "mussel-gantt-export-text", x, middle, text);
        if (issue && (text.Length > 0))
        {
            var y = Svg.Number(middle + (7.5 * textSize / TimeScale.BaseTextSize));
            AddExportPath(builder, 233, "mussel-gantt-export-issue", $"M{Svg.Number(x)} {y}H{Svg.Number(x + TimeScale.TextWidth(text, textSize))}");
        }
    }

    private void AddExportProgress(RenderTreeBuilder builder, TableRowData data, double left, double right, double middle)
    {
        var text = data.Progress.ToString(CultureInfo.InvariantCulture) + "%";
        var end = right - ExportPadding;
        var meterLeft = left + ExportPadding;
        if (data.Late is not null)
        {
            AddExportText(builder, 255, "mussel-gantt-export-text mussel-gantt-export-late mussel-gantt-export-end", end - TimeScale.TextWidth(text, textSize) - ExportPadding, middle, "!");
        }

        builder.OpenElement(240, "rect");
        builder.AddAttribute(241, "class", "mussel-gantt-export-meter");
        builder.AddAttribute(242, "x", Svg.Number(meterLeft));
        builder.AddAttribute(243, "y", Svg.Number(middle - 3));
        builder.AddAttribute(244, "width", Svg.Number(MeterWidth));
        builder.AddAttribute(245, "height", "6");
        builder.CloseElement();
        if (data.Progress > 0)
        {
            builder.OpenElement(246, "rect");
            builder.AddAttribute(247, "class", "mussel-gantt-export-done");
            builder.AddAttribute(248, "x", Svg.Number(meterLeft));
            builder.AddAttribute(249, "y", Svg.Number(middle - 3));
            builder.AddAttribute(250, "width", Svg.Number(MeterWidth * Math.Min(100, data.Progress) / 100.0));
            builder.AddAttribute(251, "height", "6");
            if ((data.Kind == RowKind.Task) && (data.Color is { } color))
            {
                builder.AddAttribute(252, "style", $"--mussel-gantt-c:{color}");
            }

            builder.CloseElement();
        }

        AddExportText(builder, 253, "mussel-gantt-export-text mussel-gantt-export-end", end, middle, text);
    }

    private static string Toggle(double left, double middle, bool expanded)
    {
        var x = left + 8;
        return expanded
            ? $"M{Svg.Number(x - 4)} {Svg.Number(middle - 2)}H{Svg.Number(x + 4)}L{Svg.Number(x)} {Svg.Number(middle + 2)}z"
            : $"M{Svg.Number(x - 2)} {Svg.Number(middle - 4)}L{Svg.Number(x + 2)} {Svg.Number(middle)}L{Svg.Number(x - 2)} {Svg.Number(middle + 4)}z";
    }

    private static void AddExportText(RenderTreeBuilder builder, int sequence, string classes, double x, double y, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        builder.OpenElement(sequence, "text");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "x", Svg.Number(x));
        builder.AddAttribute(sequence + 3, "y", Svg.Number(y));
        builder.AddContent(sequence + 4, text);
        builder.CloseElement();
    }

    private static void AddExportPath(RenderTreeBuilder builder, int sequence, string classes, string path)
    {
        if (path.Length == 0)
        {
            return;
        }

        builder.OpenElement(sequence, "path");
        builder.AddAttribute(sequence + 1, "class", classes);
        builder.AddAttribute(sequence + 2, "d", path);
        builder.CloseElement();
    }

    private sealed record ExportFrame(int Id, bool IncludeTable, int FirstDay, int LastDay);
}
