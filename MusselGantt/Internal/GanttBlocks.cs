namespace MusselGantt.Internal;

using System.Globalization;
using System.Text;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

internal readonly record struct TableBlockRow(TableRowData Data, int Index, bool Expanded, object Key, int Top, int Height);

internal readonly record struct BarBlockItem(BarRowData Data, int Index, object Key, int Top, int Lane, int Slot);

internal readonly record struct BaselineItem(string Id, int Index, double Left, double Right, bool Mark, bool OverMark, bool Dimmed, string Classes, object Key, int Top);

internal readonly record struct IndicatorItem(int Index, double Left, double Right, string Tooltip, object Key, bool Tentative, int Top);

internal readonly record struct LoadItem(double Left, double Width, int Top, int Percent, bool Over, bool Mark, bool Text, string Tooltip);

internal readonly record struct LinkItem(GanttDependency Dependency, LinkData Data);

internal sealed record LinkData(double Low, double High, string Path, bool Bad, bool Critical);

internal static class BlockItems
{
    public static bool Same<T>(IReadOnlyList<T>? x, IReadOnlyList<T> y)
        where T : struct, IEquatable<T>
    {
        if ((x is null) || (x.Count != y.Count))
        {
            return false;
        }

        for (var i = 0; i < x.Count; i++)
        {
            if (!x[i].Equals(y[i]))
            {
                return false;
            }
        }

        return true;
    }
}

internal sealed class GanttTableBlock : ComponentBase
{
    private IReadOnlyList<TableBlockRow>? renderedRows;

    private ViewColumns? renderedColumns;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TableBlockRow> Rows { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public ViewColumns Columns { get; set; } = default!;

    protected override bool ShouldRender() =>
        !ReferenceEquals(Columns, renderedColumns) || !BlockItems.Same(renderedRows, Rows);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedRows = Rows;
        renderedColumns = Columns;
        foreach (var row in Rows)
        {
            builder.OpenComponent<GanttTableRow>(0);
            builder.SetKey(row.Key);
            builder.AddComponentParameter(1, nameof(GanttTableRow.Data), row.Data);
            builder.AddComponentParameter(2, nameof(GanttTableRow.Index), row.Index);
            builder.AddComponentParameter(3, nameof(GanttTableRow.Columns), Columns);
            builder.AddComponentParameter(4, nameof(GanttTableRow.Expanded), row.Expanded);
            builder.AddComponentParameter(5, nameof(GanttTableRow.Top), row.Top);
            builder.AddComponentParameter(6, nameof(GanttTableRow.Height), row.Height);
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBarBlock : ComponentBase
{
    private IReadOnlyList<BarBlockItem>? renderedBars;

    private int renderedHeight;

    private string? renderedHatch;

    private TaskPathView? renderedPath;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<BarBlockItem> Bars { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    [Parameter]
    [EditorRequired]
    public string Hatch { get; set; } = default!;

    [Parameter]
    public TaskPathView? Path { get; set; }

    protected override bool ShouldRender() =>
        (RowHeight != renderedHeight) || !ReferenceEquals(Hatch, renderedHatch) || !ReferenceEquals(Path, renderedPath) || !BlockItems.Same(renderedBars, Bars);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedBars = Bars;
        renderedHeight = RowHeight;
        renderedHatch = Hatch;
        renderedPath = Path;
        foreach (var bar in Bars)
        {
            builder.OpenComponent<GanttBarRow>(0);
            builder.SetKey(bar.Key);
            builder.AddComponentParameter(1, nameof(GanttBarRow.Data), bar.Data);
            builder.AddComponentParameter(2, nameof(GanttBarRow.Index), bar.Index);
            builder.AddComponentParameter(3, nameof(GanttBarRow.Top), bar.Top);
            builder.AddComponentParameter(4, nameof(GanttBarRow.Lane), bar.Lane);
            builder.AddComponentParameter(5, nameof(GanttBarRow.Slot), bar.Slot);
            builder.AddComponentParameter(6, nameof(GanttBarRow.RowHeight), RowHeight);
            builder.AddComponentParameter(7, nameof(GanttBarRow.Hatch), Hatch);
            builder.AddComponentParameter(8, nameof(GanttBarRow.Dimmed), (Path is not null) && (bar.Data.Id.Length > 0) && !Path.Keeps(bar.Data.Id));
            builder.CloseComponent();
        }
    }
}

internal sealed class GanttBaselineBlock : ComponentBase
{
    private IReadOnlyList<BaselineItem>? renderedItems;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<BaselineItem> Items { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedItems, Items);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedItems = Items;
        renderedHeight = RowHeight;
        foreach (var item in Items)
        {
            var classes = new StringBuilder("mussel-gantt-baseline");
            if (item.OverMark)
            {
                classes.Append(" mussel-gantt-over-mark");
            }

            if (item.Dimmed)
            {
                classes.Append(" mussel-gantt-off-path");
            }

            if (item.Classes.Length > 0)
            {
                classes.Append(' ').Append(item.Classes);
            }

            builder.OpenElement(0, "g");
            builder.SetKey(item.Key);
            builder.AddAttribute(1, "class", classes.ToString());
            builder.AddAttribute(2, "data-id", item.Id);
            builder.AddAttribute(3, "transform", $"translate(0,{item.Top.ToString(CultureInfo.InvariantCulture)})");
            if (item.Mark)
            {
                builder.OpenElement(4, "rect");
                builder.AddAttribute(5, "class", "mussel-gantt-baseline-diamond");
                builder.AddAttribute(6, "transform", $"translate({Svg.Number((item.Left + item.Right) / 2)},0) rotate(45)");
                builder.CloseElement();
            }
            else
            {
                builder.OpenElement(7, "rect");
                builder.AddAttribute(8, "class", "mussel-gantt-baseline-bar");
                builder.AddAttribute(9, "x", Svg.Number(item.Left));
                builder.AddAttribute(10, "width", Svg.Number(item.Right - item.Left));
                builder.CloseElement();
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttIndicatorBlock : ComponentBase
{
    private IReadOnlyList<IndicatorItem>? renderedItems;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<IndicatorItem> Items { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedItems, Items);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedItems = Items;
        renderedHeight = RowHeight;
        foreach (var item in Items)
        {
            builder.OpenElement(0, "div");
            builder.SetKey(item.Key);
            builder.AddAttribute(1, "class", item.Tentative ? "mussel-gantt-indicator mussel-gantt-indicator-tentative" : "mussel-gantt-indicator");
            builder.AddAttribute(2, "data-row", item.Index);
            builder.AddAttribute(3, "data-left", Svg.Number(item.Left));
            builder.AddAttribute(4, "data-right", Svg.Number(item.Right));
            builder.AddAttribute(6, "style", $"top:{item.Top.ToString(CultureInfo.InvariantCulture)}px");
            if (item.Tooltip.Length > 0)
            {
                builder.AddAttribute(7, "title", item.Tooltip);
            }

            builder.CloseElement();
        }
    }
}

internal sealed class GanttLoadBlock : ComponentBase
{
    private const double Inset = 3;

    private const double MarkHeight = 3;

    private IReadOnlyList<LoadItem>? renderedItems;

    private int renderedHeight;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<LoadItem> Items { get; set; } = default!;

    [Parameter]
    public int RowHeight { get; set; }

    protected override bool ShouldRender() => (RowHeight != renderedHeight) || !BlockItems.Same(renderedItems, Items);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedItems = Items;
        renderedHeight = RowHeight;
        foreach (var item in Items)
        {
            if (item.Mark)
            {
                builder.OpenElement(0, "rect");
                builder.AddAttribute(1, "class", "mussel-gantt-over-mark");
                builder.AddAttribute(2, "x", Svg.Number(item.Left));
                builder.AddAttribute(3, "y", Svg.Number(item.Top));
                builder.AddAttribute(4, "width", Svg.Number(item.Width));
                builder.AddAttribute(5, "height", Svg.Number(MarkHeight));
                AddTitle(builder, item.Tooltip);
                builder.CloseElement();
                continue;
            }

            builder.OpenElement(10, "rect");
            builder.AddAttribute(11, "class", item.Over ? "mussel-gantt-load mussel-gantt-load-over" : "mussel-gantt-load");
            builder.AddAttribute(12, "x", Svg.Number(item.Left));
            builder.AddAttribute(13, "y", Svg.Number(item.Top + Inset));
            builder.AddAttribute(14, "width", Svg.Number(item.Width));
            builder.AddAttribute(15, "height", Svg.Number(RowHeight - (2 * Inset)));
            if (!item.Over)
            {
                builder.AddAttribute(16, "fill-opacity", Svg.Number(0.15 + (0.5 * Math.Min(item.Percent, 100) / 100.0)));
            }

            AddTitle(builder, item.Tooltip);
            builder.CloseElement();
            if (item.Text)
            {
                builder.OpenElement(20, "text");
                builder.AddAttribute(21, "class", "mussel-gantt-load-text");
                builder.AddAttribute(22, "x", Svg.Number(item.Left + (item.Width / 2)));
                builder.AddAttribute(23, "y", Svg.Number(item.Top + (RowHeight / 2.0)));
                builder.AddContent(24, item.Percent.ToString(CultureInfo.InvariantCulture) + "%");
                builder.CloseElement();
            }
        }
    }

    private static void AddTitle(RenderTreeBuilder builder, string tooltip)
    {
        builder.OpenElement(30, "title");
        builder.AddContent(31, tooltip);
        builder.CloseElement();
    }
}

internal sealed class GanttLinkBlock : ComponentBase
{
    private static readonly string[] Classes =
    [
        "mussel-gantt-link",
        "mussel-gantt-link mussel-gantt-link-bad",
        "mussel-gantt-link mussel-gantt-path-predecessor",
        "mussel-gantt-link mussel-gantt-path-predecessor mussel-gantt-path-slack",
        "mussel-gantt-link mussel-gantt-path-successor",
        "mussel-gantt-link mussel-gantt-path-successor mussel-gantt-path-slack",
        "mussel-gantt-link mussel-gantt-off-path",
        "mussel-gantt-link mussel-gantt-link-bad mussel-gantt-off-path",
        "mussel-gantt-link mussel-gantt-link-critical",
        "mussel-gantt-link mussel-gantt-link-critical mussel-gantt-off-path"
    ];

    private IReadOnlyList<LinkItem>? renderedLinks;

    private LinkMarkers? renderedMarkers;

    private TaskPathView? renderedPath;

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<LinkItem> Links { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public LinkMarkers Markers { get; set; } = default!;

    [Parameter]
    public TaskPathView? Path { get; set; }

    public static void Add(RenderTreeBuilder builder, LinkItem item, LinkMarkers markers, TaskPathView? path)
    {
        var dependency = item.Dependency;
        var link = item.Data;
        var look = path?.LookOf(dependency.Key, link.Bad, link.Critical) ?? TaskPathView.PlainLook(link.Bad, link.Critical);
        builder.OpenElement(0, "path");
        builder.SetKey(dependency.Key);
        builder.AddAttribute(1, "class", Classes[(int)look]);
        builder.AddAttribute(2, "data-from", dependency.PredecessorId);
        builder.AddAttribute(3, "data-to", dependency.SuccessorId);
        builder.AddAttribute(4, "data-type", (int)dependency.Type);
        builder.AddAttribute(5, "d", link.Path);
        builder.AddAttribute(6, "marker-end", markers.UrlOf(look));
        builder.CloseElement();
    }

    protected override bool ShouldRender() =>
        !ReferenceEquals(Markers, renderedMarkers) || !ReferenceEquals(Path, renderedPath) || !BlockItems.Same(renderedLinks, Links);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        renderedLinks = Links;
        renderedMarkers = Markers;
        renderedPath = Path;
        foreach (var item in Links)
        {
            Add(builder, item, Markers, Path);
        }
    }
}
