namespace MusselGantt.Languages.Japanese;

public static class JapaneseTexts
{
    public static GanttTexts Default { get; } = new()
    {
        Reasons = new Dictionary<GanttReasonKind, string>
        {
            [GanttReasonKind.Unreadable] = "「{0}」を読めません",
            [GanttReasonKind.OutOfRange] = "「{0}」は範囲外です",
            [GanttReasonKind.MissingTask] = "{0} のタスクがありません",
            [GanttReasonKind.SelfOrFamily] = "{0} は、このタスクか、その親か子のタスクです",
            [GanttReasonKind.Duplicate] = "タスク {0} との依存が重複しています",
            [GanttReasonKind.Cycle] = "依存が循環します",
            [GanttReasonKind.GroupSuccessor] = "グループには FS と SS の依存しか付けられません",
            [GanttReasonKind.FinishBeforeStart] = "終了が開始より前です",
            [GanttReasonKind.Changed] = "スケジュールが変更されました。再実行してください",
            [GanttReasonKind.Canceled] = "変更はキャンセルされました",
            [GanttReasonKind.NotAllowed] = "このタスクは変更できません",
            [GanttReasonKind.TooLarge] = "画像が大きすぎるため、ブラウザーで描画できません",
            [GanttReasonKind.FixedByConstraint] = "このタスクの日付は、制約で決まっています",
            [GanttReasonKind.FixedByMode] = "タスクモードが「できるだけ早く」のため、開始日を変更できません"
        },
        Issues = new Dictionary<GanttIssueKind, string>
        {
            [GanttIssueKind.DuplicateId] = "ID「{0}」が重複しています",
            [GanttIssueKind.InvalidParent] = "タスク「{0}」の親「{1}」がないか、親が循環しています",
            [GanttIssueKind.MilestoneWithChildren] = "マイルストーン「{0}」に子タスクがあるため、通常のタスクに変更しました",
            [GanttIssueKind.MissingDates] = "タスク「{0}」の日付を読み取れないため、タスクを除外しました",
            [GanttIssueKind.InvalidFinish] = "タスク「{0}」の終了日時が不正なため、開始日時と同じにしました",
            [GanttIssueKind.InvalidProgress] = "タスク「{0}」の進捗が 0〜100 の整数ではありませんでした",
            [GanttIssueKind.InvalidDependency] = "「{0}」から「{1}」への依存を使えません",
            [GanttIssueKind.DuplicateDependency] = "「{0}」と「{1}」の間の 2 本目の依存を外しました",
            [GanttIssueKind.GroupSuccessor] = "グループ「{1}」には FS と SS の依存しか付けられないので、「{0}」からの依存を外しました",
            [GanttIssueKind.Cycle] = "「{0}」から「{1}」への依存が循環になるので、外しました",
            [GanttIssueKind.LagOutOfRange] = "「{0}」から「{1}」への依存のラグが範囲外でした",
            [GanttIssueKind.InvalidAssignment] = "タスク「{0}」のリソース「{1}」がないか、2 回割り当てられています",
            [GanttIssueKind.InvalidCalendar] = "カレンダー「{0}」が存在しないか不正なため、修正するか、プロジェクトのカレンダーを使用しました",
            [GanttIssueKind.InvalidColor] = "色「{0}」を使えないので、外しました",
            [GanttIssueKind.UnreadableData] = "タスク「{0}」のデータを指定された型として読み込めません",
            [GanttIssueKind.InvalidDeadline] = "タスク「{0}」の期限を読めないので、外しました",
            [GanttIssueKind.InvalidConstraint] = "タスク「{0}」の制約を読めないので、外しました",
            [GanttIssueKind.InvalidResourceParent] = "リソース「{0}」の親「{1}」が無いか循環するので、外しました",
            [GanttIssueKind.InvalidUnits] = "リソース「{0}」の割り当て単位または最大単位が不正なため、100% にしました"
        },
        Columns = new Dictionary<GanttColumnKind, string>
        {
            [GanttColumnKind.Number] = "番号",
            [GanttColumnKind.Name] = "タスク名",
            [GanttColumnKind.Duration] = "期間",
            [GanttColumnKind.Start] = "開始日",
            [GanttColumnKind.Finish] = "終了日",
            [GanttColumnKind.Predecessors] = "先行タスク",
            [GanttColumnKind.Resources] = "リソース名",
            [GanttColumnKind.Progress] = "達成率",
            [GanttColumnKind.Mode] = "タスクモード",
            [GanttColumnKind.Notes] = "メモ",
            [GanttColumnKind.Slack] = "余裕",
            [GanttColumnKind.BaselineStart] = "ベースライン開始日",
            [GanttColumnKind.BaselineFinish] = "ベースライン終了日",
            [GanttColumnKind.StartVariance] = "開始のずれ",
            [GanttColumnKind.FinishVariance] = "終了のずれ",
            [GanttColumnKind.Deadline] = "期限",
            [GanttColumnKind.Constraint] = "制約タイプ",
            [GanttColumnKind.ConstraintDate] = "制約日",
            [GanttColumnKind.Calendar] = "タスクカレンダー",
            [GanttColumnKind.IgnoreResourceCalendars] = "リソースカレンダーを無視"
        },
        Violations = new Dictionary<GanttTaskEnd, string>
        {
            [GanttTaskEnd.Start] = "開始が {0} より前です({1})",
            [GanttTaskEnd.Finish] = "終了が {0} より前です({1})"
        },
        ConstraintViolations = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "開始が {0} より前です({1})",
            [GanttConstraintType.StartNoLaterThan] = "開始が {0} より後です({1})",
            [GanttConstraintType.FinishNoEarlierThan] = "終了が {0} より前です({1})",
            [GanttConstraintType.FinishNoLaterThan] = "終了が {0} より後です({1})",
            [GanttConstraintType.MustStartOn] = "開始が {0} ではありません({1})",
            [GanttConstraintType.MustFinishOn] = "終了が {0} ではありません({1})"
        },
        LateReasons = new Dictionary<GanttLateReason, string>
        {
            [GanttLateReason.Start] = "開始の遅れ",
            [GanttLateReason.Progress] = "進捗の遅れ",
            [GanttLateReason.Finish] = "終了の遅れ"
        },
        Commands = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Undo"] = "元に戻す",
            ["Redo"] = "やり直し",
            ["Cut"] = "切り取り",
            ["Copy"] = "コピー",
            ["Paste"] = "貼り付け",
            ["InsertTask"] = "タスクを挿入",
            ["Delete"] = "削除",
            ["Indent"] = "字下げ",
            ["Outdent"] = "字上げ",
            ["MoveUp"] = "上へ移動",
            ["MoveDown"] = "下へ移動",
            ["Link"] = "タスクをつなぐ",
            ["Unlink"] = "つながりを外す",
            ["SetAuto"] = "自動にする",
            ["SetManual"] = "手動にする",
            ["Expand"] = "開く",
            ["Collapse"] = "閉じる",
            ["ExpandAll"] = "すべて展開",
            ["CollapseAll"] = "すべて折りたたむ",
            ["ExpandToLevel"] = "階層を指定して展開",
            ["TaskInformation"] = "タスクの情報",
            ["MoveEarlier"] = "1 稼働日前へ",
            ["MoveLater"] = "1 稼働日後へ",
            ["EndEarlier"] = "終了を 1 稼働日前へ",
            ["EndLater"] = "終了を 1 稼働日後へ",
            ["ZoomIn"] = "拡大",
            ["ZoomOut"] = "縮小",
            ["ResetZoom"] = "既定の倍率",
            ["ZoomToFit"] = "全体を表示",
            ["ScrollToToday"] = "今日へ",
            ["ScrollToTask"] = "選んだタスクへ",
            ["ScrollToStart"] = "全体の初めへ",
            ["ScrollToEnd"] = "全体の終わりへ",
            ["SelectAll"] = "すべて選択",
            ["Reschedule"] = "計算し直す",
            ["EditDependency"] = "依存を直す",
            ["HideColumn"] = "列を非表示",
            ["ShowColumn"] = "列を表示",
            ["TaskPath"] = "経路の強調",
            ["CriticalPath"] = "クリティカルパス",
            ["Baseline"] = "ベースライン",
            ["SaveBaseline"] = "ベースラインを保存",
            ["ChangePreview"] = "変更プレビュー",
            ["ReapplyFilter"] = "絞り込みを再適用",
            ["ClearFilter"] = "絞り込みを外す",
            ["ResourceView"] = "リソースビュー"
        },
        Modes = new Dictionary<GanttTaskMode, string>
        {
            [GanttTaskMode.Auto] = "自動スケジュール",
            [GanttTaskMode.Manual] = "手動スケジュール",
            [GanttTaskMode.AsSoonAsPossible] = "できるだけ早く"
        },
        ConstraintTypes = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "指定日以後に開始",
            [GanttConstraintType.StartNoLaterThan] = "指定日までに開始",
            [GanttConstraintType.FinishNoEarlierThan] = "指定日以後に終了",
            [GanttConstraintType.FinishNoLaterThan] = "指定日までに終了",
            [GanttConstraintType.MustStartOn] = "指定日に開始",
            [GanttConstraintType.MustFinishOn] = "指定日に終了"
        },
        DependencyTypes = new Dictionary<GanttDependencyType, string>
        {
            [GanttDependencyType.FinishToStart] = "終了-開始 (FS)",
            [GanttDependencyType.StartToStart] = "開始-開始 (SS)",
            [GanttDependencyType.FinishToFinish] = "終了-終了 (FF)",
            [GanttDependencyType.StartToFinish] = "開始-終了 (SF)"
        },
        ShowColumnFormat = "「{0}」を表示",
        TodayText = "今日",
        PushedTasksFormat = "{0} 件のタスクの日程を変更しました",
        ChangePreviewFormat = "{0} 件のタスクの日程が変更されます",
        NewViolationsFormat = "違反が {0} 件増えます",
        LateFormat = "{0}({1})",
        BaselineFormat = "ベースライン: {0} – {1}(終了 {2})",
        MissedDeadlineFormat = "{0}({1}過ぎる)",
        CellInputLabel = "セルの入力",
        UnreadCellsFormat = "{0} 個のセルを読めませんでした",
        DependencyTitle = "タスクの依存",
        PredecessorLabel = "先行",
        SuccessorLabel = "後続",
        TypeLabel = "種類",
        LagLabel = "ラグ",
        DeleteText = "削除",
        OkText = "OK",
        CancelText = "キャンセル",
        ConfirmText = "確定",
        YesText = "はい",
        NoText = "いいえ",
        TotalRowName = "全体",
        UnassignedRowName = "割り当てられていないタスク",
        WorkingDayUnit = "日",
        CalendarDayUnit = "暦日",
        WorkingHourUnit = "時間",
        WorkingMinuteUnit = "分",
        ListSeparator = ",",
        ListSeparators = [",", "、", ";"],
        DateWithDayFormat = "{0}({1})",
        YearFormat = "{0}年",
        YearMonthFormat = "{0}年{1}月",
        MonthFormat = "{1}月",
        QuarterFormat = "第{3}四半期",
        WeekFormat = "{4}週 {5}",
        HourFormat = "{0}",
        MinuteFormat = "{1}",
        DateTimeFormat = "{0} {1}",
        DateForms =
        [
            "ggge年M月d日",
            "gge年M月d日",
            "ggge/M/d",
            "ge/M/d",
            "yyyy年M月d日",
            "yy年M月d日",
            "M月d日"
        ],
        Eras =
        [
            new GanttEra("明治", "明", "M", new DateOnly(1868, 10, 23)),
            new GanttEra("大正", "大", "T", new DateOnly(1912, 7, 30)),
            new GanttEra("昭和", "昭", "S", new DateOnly(1926, 12, 25)),
            new GanttEra("平成", "平", "H", new DateOnly(1989, 1, 8)),
            new GanttEra("令和", "令", "R", new DateOnly(2019, 5, 1))
        ],
        EraFirstYear = "元",
        Readings = new GanttCharacterMap("ー‐―", "-"),
        DateReadings = new GanttCharacterMap("・", "/")
    };
}
