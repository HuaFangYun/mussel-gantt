namespace Example.Client.Components;

using System.Text;
using System.Text.Json;

public static class SampleSchedules
{
    private const int GroupsPerPhase = 10;

    private const int LeavesPerGroup = 19;

    private static readonly TimeOnly DayStart = new(8, 0);

    private static readonly TimeOnly DayEnd = new(17, 0);

    private static readonly (int Month, int Day)[] Holidays = [(1, 1), (1, 2), (1, 3), (2, 11), (4, 29), (5, 3), (5, 4), (5, 5), (8, 11), (9, 23), (11, 3), (11, 23), (12, 29), (12, 30), (12, 31)];

    public static Gantt Basic(DateOnly today) => Basic(today, 10);

    public static Gantt Planned(DateOnly today, GanttSnapshot baseline)
    {
        var gantt = Basic(today);
        using (gantt.BeginUpdate())
        {
            gantt.Replace(gantt.Find("join")! with { Deadline = baseline.Find("join")!.Finish });
            gantt.Replace(gantt.Find("launch")! with { Deadline = gantt.Find("launch")!.Finish.AddDays(3) });
        }

        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    public static GanttSnapshot PlannedBaseline(DateOnly today) => Basic(today, 7).Snapshot;

    public static IReadOnlyList<GanttMarker> BasicMarkers(Gantt gantt, DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return
        [
            new GanttMarker { Start = monday.AddDays(-14).ToDateTime(DayStart), Finish = monday.AddDays(-3).ToDateTime(DayEnd), Text = "スプリント 2" },
            new GanttMarker { Start = gantt.Find("test")!.Finish, Text = "リリース判定" }
        ];
    }

    public static Gantt Colored(DateOnly today)
    {
        var gantt = Basic(today);
        using (gantt.BeginUpdate())
        {
            gantt.Replace(gantt.Find("test")! with { Color = "#8250df" });
            gantt.Replace(gantt.Find("accept")! with { Color = "#cf222e" });
            gantt.Replace(gantt.Snapshot.Resources.First(static x => x.Id == "tanaka") with { Color = "#bf8700" });
        }

        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    public static Gantt Staffed(DateOnly today)
    {
        var start = today.AddDays(-7 - (((int)today.DayOfWeek + 6) % 7));
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            DateOnly Day(int days) => gantt.Snapshot.AddWorkingDays(start, days);
            gantt.SetCalendars(
            [
                new GanttCalendar { Name = "標準" },
                new GanttCalendar
                {
                    Id = "sato",
                    Name = "佐藤のカレンダー",
                    BaseCalendarId = "standard",
                    Days = [new GanttCalendarDay { Date = Day(6), Kind = GanttDayKind.NonWorking, Name = "休暇" }, new GanttCalendarDay { Date = Day(7), Kind = GanttDayKind.NonWorking, Name = "休暇" }]
                }
            ], "standard");
            gantt.Add(new GanttResource { Id = "dev", Name = "開発チーム", MaxUnits = 300 });
            gantt.Add(new GanttResource { Id = "aoki", Name = "青木", ParentId = "dev" });
            gantt.Add(new GanttResource { Id = "sato", Name = "佐藤", ParentId = "dev", CalendarId = "sato" });
            gantt.Add(new GanttResource { Id = "suzuki", Name = "鈴木", ParentId = "dev" });
            gantt.Add(new GanttResource { Id = "ui", Name = "デザインチーム", MaxUnits = 200 });
            gantt.Add(new GanttResource { Id = "tanaka", Name = "田中", ParentId = "ui" });
            gantt.Add(new GanttResource { Id = "ito", Name = "伊藤", ParentId = "ui" });
            Group(gantt, "design", "デザイン", start);
            Staff(gantt, "wire", "ワイヤーフレーム", "design", Day(0), 4, new GanttAssignment("tanaka"));
            Staff(gantt, "visual", "画面デザイン", "design", Day(4), 5, new GanttAssignment("ito"));
            Staff(gantt, "icons", "アイコン作成", "design", Day(2), 6, new GanttAssignment("ito", 50), new GanttAssignment("suzuki", 50));
            Group(gantt, "build", "開発", start);
            Staff(gantt, "api", "API 作成", "build", Day(0), 8, new GanttAssignment("aoki"));
            Staff(gantt, "batch", "バッチ作成", "build", Day(3), 4, new GanttAssignment("aoki"));
            Staff(gantt, "pages", "画面作成", "build", Day(4), 5, new GanttAssignment("sato"));
            Staff(gantt, "review", "コードレビュー", "build", Day(0), 10, new GanttAssignment("suzuki", 50));
            Group(gantt, "release", "公開", start);
            Staff(gantt, "manual", "マニュアル作成", "release", Day(9), 3);
            Staff(gantt, "check", "公開前確認", "release", Day(12), 2);
            Milestone(gantt, "launch", "公開", "release", Day(13));
            Link(gantt, "wire", "visual");
            Link(gantt, "visual", "pages", GanttDependencyType.StartToStart);
            Link(gantt, "manual", "check");
            Link(gantt, "check", "launch");
            gantt.SetProgress("wire", 100);
            gantt.SetProgress("api", 40);
            gantt.SetStatusDate(EndOf(today));
        }

        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    public static Gantt Hours(DateOnly today)
    {
        var day = today.DayOfWeek switch
        {
            DayOfWeek.Saturday => today.AddDays(2),
            DayOfWeek.Sunday => today.AddDays(1),
            _ => today
        };
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.SetCalendars(
            [
                new GanttCalendar { Name = "標準", WorkingTimes = [new(TimeSpan.FromHours(9), TimeSpan.FromHours(12)), new(TimeSpan.FromHours(13), TimeSpan.FromHours(18))] },
                new GanttCalendar { Id = "night", Name = "夜勤", WorkingTimes = [new(TimeSpan.Zero, TimeSpan.FromHours(6)), new(TimeSpan.FromHours(22), TimeSpan.FromHours(24))], WeekDays = [] }
            ], "standard");
            gantt.Add(new GanttResource { Id = "aoki", Name = "青木" });
            gantt.Add(new GanttResource { Id = "sato", Name = "佐藤" });
            var nine = day.ToDateTime(new TimeOnly(9, 0));
            gantt.Add(new GanttTask { Id = "switch", Name = "システム更改", Start = nine, Finish = nine });
            Hourly(gantt, "backup", "バックアップ", nine, 2, "aoki");
            gantt.Add(new GanttTask { Id = "stop", Name = "サービス停止", ParentId = "switch", Kind = GanttTaskKind.Milestone, Start = nine, Finish = nine });
            Hourly(gantt, "move", "データ移行", nine, 3, "aoki");
            Hourly(gantt, "verify", "動作確認", nine, 2, "sato");
            var late = day.ToDateTime(new TimeOnly(22, 0));
            gantt.Add(new GanttTask { Id = "night", Name = "夜間バッチ", ParentId = "switch", Start = late, Finish = late, CalendarId = "night" });
            gantt.SetWorkingTime("night", TimeSpan.FromHours(4));
            Hourly(gantt, "report", "結果報告", nine, 1, "sato");
            Link(gantt, "backup", "stop");
            Link(gantt, "stop", "move");
            gantt.Connect(new GanttDependency { PredecessorId = "move", SuccessorId = "verify", Lag = new GanttLag(1, GanttLagUnit.WorkingHours) });
            Link(gantt, "verify", "night");
            Link(gantt, "night", "report");
            gantt.Reschedule();
            gantt.SetProgress("backup", 100);
        }

        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    public static Gantt Large(int tasks, DateOnly start)
    {
        var gantt = new Gantt();
        gantt.LoadJson(LargeJson(PhasesFor(tasks), start));
        gantt.Reschedule();
        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    private static Gantt Basic(DateOnly today, int pagesDays)
    {
        var start = today.AddDays(-21 - (((int)today.DayOfWeek + 6) % 7));
        var gantt = new Gantt();
        using (gantt.BeginUpdate())
        {
            gantt.Add(new GanttResource { Id = "aoki", Name = "青木" });
            gantt.Add(new GanttResource { Id = "sato", Name = "佐藤" });
            gantt.Add(new GanttResource { Id = "suzuki", Name = "鈴木" });
            gantt.Add(new GanttResource { Id = "tanaka", Name = "田中" });
            Group(gantt, "plan", "企画", start);
            Task(gantt, "needs", "要件整理", "plan", start, 5, "aoki");
            Task(gantt, "survey", "競合調査", "plan", start, 3, "sato");
            Milestone(gantt, "approve", "企画承認", "plan", start);
            Group(gantt, "design", "設計", start);
            Task(gantt, "screens", "画面設計", "design", start, 6, "suzuki");
            Task(gantt, "data", "データ設計", "design", start, 4, "tanaka");
            Milestone(gantt, "review", "設計確認", "design", start);
            Group(gantt, "build", "開発", start);
            Task(gantt, "pages", "画面作成", "build", start, pagesDays, "suzuki", "sato");
            Task(gantt, "api", "API 作成", "build", start, 8, "tanaka");
            Task(gantt, "join", "結合", "build", start, 4, "aoki");
            Group(gantt, "test", "テスト", start);
            gantt.Add(new GanttTask { Id = "accept", Name = "受け入れテスト", ParentId = "test", Start = StartOf(start.AddDays(29)), Finish = EndOf(start.AddDays(32)), Mode = GanttTaskMode.Manual, Assignments = [new("aoki")], Notes = "手動スケジュールのタスク" });
            Task(gantt, "fix", "不具合修正", "test", start, 3, "suzuki");
            Group(gantt, "release", "公開", start);
            Task(gantt, "prepare", "公開準備", "release", start, 2, "tanaka");
            Milestone(gantt, "launch", "公開", "release", start);
            Link(gantt, "needs", "approve");
            Link(gantt, "survey", "approve");
            Link(gantt, "needs", "survey", GanttDependencyType.StartToStart, 2);
            Link(gantt, "approve", "screens");
            Link(gantt, "screens", "data", GanttDependencyType.StartToStart, 2);
            Link(gantt, "screens", "review");
            Link(gantt, "data", "review");
            Link(gantt, "review", "pages");
            Link(gantt, "review", "api");
            Link(gantt, "pages", "join");
            Link(gantt, "api", "join");
            Link(gantt, "join", "accept");
            Link(gantt, "accept", "fix");
            Link(gantt, "fix", "prepare");
            Link(gantt, "prepare", "launch");
            gantt.Reschedule();
            Constrain(gantt, "api", GanttConstraintType.StartNoEarlierThan, StartOf(gantt.Snapshot.AddWorkingDays(DateOnly.FromDateTime(gantt.Find("api")!.Start), 1)));
            Constrain(gantt, "review", GanttConstraintType.MustStartOn, gantt.Find("review")!.Start);
            Constrain(gantt, "launch", GanttConstraintType.FinishNoLaterThan, EndOf(gantt.Snapshot.AddWorkingDays(DateOnly.FromDateTime(gantt.Find("launch")!.Finish), 5)));
            gantt.Replace(gantt.Find("join")! with { Mode = GanttTaskMode.AsSoonAsPossible });
            gantt.SetProgress("needs", 100);
            gantt.SetProgress("survey", 100);
            gantt.SetProgress("approve", 100);
            gantt.SetProgress("screens", 100);
            gantt.SetProgress("data", 60);
            gantt.SetProgress("pages", 10);
            gantt.SetStatusDate(EndOf(today));
        }

        gantt.ClearHistory();
        gantt.MarkSaved();
        return gantt;
    }

    private static int PhasesFor(int tasks) => Math.Max(1, (int)Math.Round((double)tasks / (1 + (GroupsPerPhase * (1 + LeavesPerGroup)))));

    private static void Group(Gantt gantt, string id, string name, DateOnly start) =>
        gantt.Add(new GanttTask { Id = id, Name = name, Start = StartOf(start), Finish = StartOf(start) });

    private static void Task(Gantt gantt, string id, string name, string parent, DateOnly start, int days, params string[] resources) =>
        gantt.Add(new GanttTask { Id = id, Name = name, ParentId = parent, Start = StartOf(start), Finish = EndOf(start.AddDays(days - 1)), Assignments = [.. resources.Select(static x => new GanttAssignment(x))] });

    private static void Staff(Gantt gantt, string id, string name, string parent, DateOnly start, int days, params GanttAssignment[] assignments)
    {
        gantt.Add(new GanttTask { Id = id, Name = name, ParentId = parent, Start = StartOf(start), Finish = EndOf(start), Assignments = [.. assignments] });
        gantt.SetDuration(id, days);
    }

    private static void Hourly(Gantt gantt, string id, string name, DateTime start, int hours, string resource)
    {
        gantt.Add(new GanttTask { Id = id, Name = name, ParentId = "switch", Start = start, Finish = start, Assignments = [new(resource)] });
        gantt.SetWorkingTime(id, TimeSpan.FromHours(hours));
    }

    private static void Milestone(Gantt gantt, string id, string name, string parent, DateOnly date) =>
        gantt.Add(new GanttTask { Id = id, Name = name, ParentId = parent, Kind = GanttTaskKind.Milestone, Start = EndOf(date), Finish = EndOf(date) });

    private static void Constrain(Gantt gantt, string id, GanttConstraintType type, DateTime date) =>
        gantt.Replace(gantt.Find(id)! with { Constraint = new GanttConstraint(type, date) });

    private static void Link(Gantt gantt, string from, string to, GanttDependencyType type = GanttDependencyType.FinishToStart, int lag = 0) =>
        gantt.Connect(new GanttDependency { PredecessorId = from, SuccessorId = to, Type = type, Lag = new GanttLag(lag) });

    private static DateTime StartOf(DateOnly date) => date.ToDateTime(DayStart);

    private static DateTime EndOf(DateOnly date) => date.ToDateTime(DayEnd);

    private static string LargeJson(int phases, DateOnly start)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", "mussel-gantt");
            writer.WriteNumber("version", 1);
            writer.WriteStartArray("resources");
            for (var r = 0; r < 20; r++)
            {
                writer.WriteStartObject();
                writer.WriteString("id", $"r{r}");
                writer.WriteString("name", $"メンバー {r + 1}");
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartObject("calendar");
            writer.WriteStartArray("days");
            for (var year = start.Year; year < start.Year + 6; year++)
            {
                foreach (var (month, day) in Holidays)
                {
                    writer.WriteStartObject();
                    writer.WriteString("date", new DateOnly(year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    writer.WriteString("kind", "nonWorking");
                    writer.WriteEndObject();
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteStartArray("tasks");
            var date = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var serial = 0;
            for (var p = 0; p < phases; p++)
            {
                writer.WriteStartObject();
                writer.WriteString("id", $"p{p}");
                writer.WriteString("name", $"フェーズ {p + 1}");
                writer.WriteEndObject();
                for (var g = 0; g < GroupsPerPhase; g++)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", $"p{p}g{g}");
                    writer.WriteString("name", $"作業 {p + 1}.{g + 1}");
                    writer.WriteString("parent", $"p{p}");
                    writer.WriteEndObject();
                    for (var t = 0; t < LeavesPerGroup; t++)
                    {
                        serial++;
                        var milestone = t == LeavesPerGroup - 1;
                        writer.WriteStartObject();
                        writer.WriteString("id", $"p{p}g{g}t{t}");
                        writer.WriteString("name", milestone ? $"確認 {p + 1}.{g + 1}" : $"タスク {p + 1}.{g + 1}.{t + 1}");
                        if (milestone)
                        {
                            writer.WriteString("kind", "milestone");
                        }

                        writer.WriteString("start", date);
                        writer.WriteString("finish", milestone ? date : start.AddDays(serial % 5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        if ((p == 0) && (t < 6))
                        {
                            writer.WriteNumber("progress", t * 15);
                        }

                        if (serial % 97 == 0)
                        {
                            writer.WriteString("mode", "manual");
                        }

                        writer.WriteString("parent", $"p{p}g{g}");
                        writer.WriteStartArray("resources");
                        writer.WriteStringValue($"r{serial % 20}");
                        writer.WriteEndArray();
                        writer.WriteEndObject();
                    }
                }
            }

            writer.WriteEndArray();
            writer.WriteStartArray("dependencies");
            for (var p = 0; p < phases; p++)
            {
                if (p > 0)
                {
                    LinkJson(writer, $"p{p - 1}", $"p{p}", null);
                }

                for (var g = 0; g < GroupsPerPhase; g++)
                {
                    if (g > 0)
                    {
                        LinkJson(writer, $"p{p}g{g - 1}", $"p{p}g{g}", "SS", 2);
                    }

                    for (var t = 0; t < LeavesPerGroup; t++)
                    {
                        if (t > 0)
                        {
                            LinkJson(writer, $"p{p}g{g}t{t - 1}", $"p{p}g{g}t{t}", null);
                        }

                        if (g > 0)
                        {
                            LinkJson(writer, $"p{p}g{g - 1}t{t}", $"p{p}g{g}t{t}", "SS");
                        }
                    }
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void LinkJson(Utf8JsonWriter writer, string from, string to, string? type, int lag = 0)
    {
        writer.WriteStartObject();
        writer.WriteString("predecessor", from);
        writer.WriteString("successor", to);
        if (type is not null)
        {
            writer.WriteString("type", type);
        }

        if (lag != 0)
        {
            writer.WriteNumber("lag", lag);
        }

        writer.WriteEndObject();
    }
}
