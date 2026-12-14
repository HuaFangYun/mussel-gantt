namespace MusselGantt;

public enum GanttExportBackground
{
    Transparent,
    Theme
}

public enum GanttExportRange
{
    Tasks,
    Visible
}

public enum GanttImageFormat
{
    Png,
    Jpeg
}

public sealed record GanttSvgExportOptions
{
    public bool IncludeTable { get; init; } = true;

    public GanttExportRange Range { get; init; }

    public GanttExportBackground Background { get; init; } = GanttExportBackground.Theme;

    public bool EmbedFonts { get; init; }
}

public sealed record GanttImageExportOptions
{
    internal const double DefaultScale = 1;

    internal const double DefaultQuality = 0.92;

    public bool IncludeTable { get; init; } = true;

    public GanttExportRange Range { get; init; }

    public GanttExportBackground Background { get; init; } = GanttExportBackground.Theme;

    public GanttImageFormat Format { get; init; }

    public double Scale { get; init; } = DefaultScale;

    public double Quality { get; init; } = DefaultQuality;
}

public sealed class GanttExportResult
{
    internal GanttExportResult(Stream? content, GanttReason? error)
    {
        Content = content;
        Error = error;
    }

    public Stream? Content { get; }

    public GanttReason? Error { get; }
}
