namespace MusselGantt.Internal;

using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.JSInterop;

internal static class ScriptCalls
{
    public static string KindName(GanttReasonKind kind) =>
        String.Create(kind.ToString().Length, kind.ToString(), static (span, name) =>
        {
            name.CopyTo(span);
            span[0] = Char.ToLowerInvariant(span[0]);
        });

    public static string[] Flatten(IEnumerable<GanttDependencyKey> keys)
    {
        var list = new List<string>();
        foreach (var key in keys)
        {
            list.Add(key.PredecessorId);
            list.Add(key.SuccessorId);
        }

        return [.. list];
    }

    public static GanttDependencyKey[] Keys(string[]? flat)
    {
        if (flat is null)
        {
            return [];
        }

        var keys = new GanttDependencyKey[flat.Length / 2];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = new GanttDependencyKey(flat[i * 2], flat[(i * 2) + 1]);
        }

        return keys;
    }

    public static async Task ReleaseAsync(IJSObjectReference? attached, IJSObjectReference? loaded)
    {
        try
        {
            if (attached is not null)
            {
                try
                {
                    await attached.InvokeVoidAsync("dispose").ConfigureAwait(true);
                }
                catch (JSException)
                {
                }

                await attached.DisposeAsync().ConfigureAwait(true);
            }

            if (loaded is not null)
            {
                await loaded.DisposeAsync().ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException)
        {
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }
}

internal sealed record ScriptOptions
{
    public required double ScrollX { get; init; }

    public required double ScrollTop { get; init; }

    public required double MinDayWidth { get; init; }

    public required double MaxDayWidth { get; init; }

    public required IReadOnlyList<double> BandLimits { get; init; }

    public required IReadOnlyList<double> HourBandLimits { get; init; }

    public required double MinColumnWidth { get; init; }

    public required double MinTableWidth { get; init; }

    public required double BarSpace { get; init; }

    public required double DefaultDayWidth { get; init; }
}

internal sealed record ScriptState(bool ReadOnly, bool Wait, bool Clicks, bool Dependencies, bool Revert, int WeekStart, bool Fill, bool Adds, bool Total)
{
    public bool Hourly { get; init; }

    public double MaxDayWidth { get; init; }

    public int DurationUnit { get; init; }

    public bool ByResource { get; init; }

    public bool Drops { get; init; }
}

internal sealed record ScriptInitial(ScriptState State, ScriptCalendar Calendar, IReadOnlyDictionary<string, ScriptCalendar> TaskCalendars, IReadOnlyList<string> Resources, IReadOnlyList<string> CalendarNames, ScriptTexts Texts, IReadOnlyList<ScriptCommand> Commands);

internal sealed record ScriptCommitResult(bool Accepted, long Version, string? Reason, int Rejections, string? Id = null, string? Notice = null);

internal sealed record ScriptCommand(string Name, IReadOnlyList<string> Keys, bool Enabled, bool Local);

internal sealed record ScriptCalendar(IReadOnlyList<int> Off, IReadOnlyList<int> Days, IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string> Colors)
{
    public IReadOnlyList<IReadOnlyList<int>> WeekTimes { get; init; } = [];

    public IReadOnlyList<int> DayTimes { get; init; } = [];

    public IReadOnlyList<int> Nominal { get; init; } = [];
}

internal sealed record ScriptTexts
{
    public required string DatePattern { get; init; }

    public required string EditDatePattern { get; init; }

    public required string DateSeparator { get; init; }

    public required string EraName { get; init; }

    public required IReadOnlyList<string> DayNames { get; init; }

    public required IReadOnlyList<string> MonthNames { get; init; }

    public required IReadOnlyList<string> AbbreviatedMonthNames { get; init; }

    public required string DateWithDay { get; init; }

    public required string DateTime { get; init; }

    public required string WorkingDayUnit { get; init; }

    public required string WorkingHourUnit { get; init; }

    public required string WorkingMinuteUnit { get; init; }

    public required IReadOnlyDictionary<string, string> Reasons { get; init; }

    public required IReadOnlyList<string> DependencyTypes { get; init; }

    public required IReadOnlyList<string> Modes { get; init; }

    public required IReadOnlyList<string> ConstraintTypes { get; init; }

    public required string YearMonth { get; init; }

    public required string ListSeparator { get; init; }

    public required IReadOnlyList<string> ListSeparators { get; init; }

    public required string TodayText { get; init; }

    public required string CellInputLabel { get; init; }

    public required string DependencyTitle { get; init; }

    public required string PredecessorLabel { get; init; }

    public required string SuccessorLabel { get; init; }

    public required string TypeLabel { get; init; }

    public required string LagLabel { get; init; }

    public required string DeleteText { get; init; }

    public required string OkText { get; init; }

    public required string CancelText { get; init; }

    public required string ConfirmText { get; init; }

    public required string YesText { get; init; }

    public required string NoText { get; init; }
}

internal sealed record ScriptMenuEntry(string Name, string Label, string? Key, bool Enabled, string? Argument, bool? Checked = null);

internal sealed record ScriptTargets(IReadOnlyDictionary<string, string> Targets, IReadOnlyDictionary<string, string> Numbers);

internal sealed record ScriptRefusal(int From, int To, string Reason);

internal sealed record ScriptReorder(int Count, string? Reason, IReadOnlyList<ScriptRefusal> Refused);

internal sealed record ScriptRange(int From, int To);

internal sealed record ScriptMove(int Count, string? Reason, IReadOnlyList<ScriptRange> Rows)
{
    public IReadOnlyList<string>? Ids { get; init; }
}

internal sealed record ScriptDrops(string Marks, IReadOnlyList<int> Calendars, IReadOnlyList<ScriptCalendar> Definitions);

internal sealed record ScriptExternal(IReadOnlyList<ScriptRefusal> Refused, IReadOnlyList<int> Calendars, IReadOnlyList<ScriptCalendar> Definitions);

internal sealed record ScriptDropItem(string? Value, string? Name, string? Color, double? Duration, GanttDurationUnit? Unit);

internal sealed record ScriptDependency(string PredecessorId, string SuccessorId, string Predecessor, string Successor, int Type, string Lag);

internal sealed record ScriptExportOptions
{
    public int Frame { get; init; }

    public required string Format { get; init; }

    public bool Background { get; init; }

    public bool Fonts { get; init; }

    public double Scale { get; init; } = 1;

    public double Quality { get; init; } = 0.92;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, GenerationMode = JsonSourceGenerationMode.Serialization)]
[JsonSerializable(typeof(ScriptOptions))]
[JsonSerializable(typeof(ScriptState))]
[JsonSerializable(typeof(ScriptInitial))]
[JsonSerializable(typeof(ScriptCommitResult))]
[JsonSerializable(typeof(List<ScriptCommand>))]
[JsonSerializable(typeof(ScriptCalendar))]
[JsonSerializable(typeof(Dictionary<string, ScriptCalendar>))]
[JsonSerializable(typeof(ScriptTexts))]
[JsonSerializable(typeof(List<ScriptMenuEntry>))]
[JsonSerializable(typeof(ScriptTargets))]
[JsonSerializable(typeof(ScriptReorder))]
[JsonSerializable(typeof(ScriptMove))]
[JsonSerializable(typeof(ScriptDrops))]
[JsonSerializable(typeof(ScriptExternal))]
[JsonSerializable(typeof(ScriptDependency))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(ScriptExportOptions))]
internal sealed partial class ScriptJsonContext : JsonSerializerContext;

internal static class ScriptJson
{
    public static JsonElement ToElement(ScriptOptions value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptOptions);

    public static JsonElement ToElement(ScriptState value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptState);

    public static JsonElement ToElement(ScriptInitial value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptInitial);

    public static JsonElement ToElement(ScriptCommitResult value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptCommitResult);

    public static JsonElement ToElement(List<ScriptCommand> value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ListScriptCommand);

    public static JsonElement ToElement(ScriptCalendar value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptCalendar);

    public static JsonElement ToElement(Dictionary<string, ScriptCalendar> value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.DictionaryStringScriptCalendar);

    public static JsonElement ToElement(ScriptTexts value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptTexts);

    public static JsonElement ToElement(List<ScriptMenuEntry> value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ListScriptMenuEntry);

    public static JsonElement ToElement(ScriptTargets value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptTargets);

    public static JsonElement ToElement(ScriptReorder value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptReorder);

    public static JsonElement ToElement(ScriptMove value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptMove);

    public static JsonElement ToElement(ScriptDrops value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptDrops);

    public static JsonElement ToElement(ScriptExternal value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptExternal);

    public static JsonElement ToElement(ScriptDependency value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptDependency);

    public static JsonElement ToElement(List<string> value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ListString);

    public static JsonElement ToElement(ScriptExportOptions value) => JsonSerializer.SerializeToElement(value, ScriptJsonContext.Default.ScriptExportOptions);
}
