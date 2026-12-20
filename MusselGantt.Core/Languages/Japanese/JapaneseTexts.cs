namespace MusselGantt.Languages.Japanese;

public static class JapaneseTexts
{
    public static GanttTexts Default { get; } = new()
    {
        Reasons = new Dictionary<GanttReasonKind, string>
        {
            [GanttReasonKind.Unreadable] = "「{0}」を読み取れません",
            [GanttReasonKind.OutOfRange] = "「{0}」は範囲外です",
            [GanttReasonKind.MissingTask] = "タスク {0} が存在しません",
            [GanttReasonKind.SelfOrFamily] = "タスク {0} は、このタスク自身、親タスク、または子タスクです",
            [GanttReasonKind.Duplicate] = "タスク {0} との依存が重複しています",
            [GanttReasonKind.Cycle] = "依存が循環します",
            [GanttReasonKind.GroupSuccessor] = "グループには FS と SS の依存しか設定できません",
            [GanttReasonKind.FinishBeforeStart] = "終了日が開始日より前です",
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
            [GanttIssueKind.InvalidParent] = "タスク「{0}」の親「{1}」が存在しないか、親子関係が循環しているため、最上位に移動しました",
            [GanttIssueKind.MilestoneWithChildren] = "マイルストーン「{0}」に子タスクがあるため、通常のタスクに変更しました",
            [GanttIssueKind.MissingDates] = "タスク「{0}」の日付を読み取れないため、タスクを除外しました",
            [GanttIssueKind.InvalidFinish] = "タスク「{0}」の終了日時が不正なため、開始日時と同じにしました",
            [GanttIssueKind.InvalidProgress] = "タスク「{0}」の達成率が不正なため、0～100 の整数にしました",
            [GanttIssueKind.InvalidDependency] = "「{0}」から「{1}」への依存が不正なため、除外しました",
            [GanttIssueKind.DuplicateDependency] = "「{0}」と「{1}」の間の重複する依存を除外しました",
            [GanttIssueKind.GroupSuccessor] = "グループ「{1}」には FS と SS の依存しか設定できないため、「{0}」からの依存を除外しました",
            [GanttIssueKind.Cycle] = "「{0}」から「{1}」への依存が循環するため、除外しました",
            [GanttIssueKind.LagOutOfRange] = "「{0}」から「{1}」への依存のラグが範囲外のため、上限または下限の値にしました",
            [GanttIssueKind.InvalidAssignment] = "タスク「{0}」のリソース「{1}」が存在しないか、重複して割り当てられているため、割り当てを除外しました",
            [GanttIssueKind.InvalidCalendar] = "カレンダー「{0}」が不正な場合は修正し、存在しない場合はプロジェクトのカレンダーを使用しました",
            [GanttIssueKind.InvalidColor] = "色「{0}」が不正なため、無視しました",
            [GanttIssueKind.UnreadableData] = "タスク「{0}」のデータを指定された型として読み込めません",
            [GanttIssueKind.InvalidDeadline] = "タスク「{0}」の期限を読み取れないため、期限を無視しました",
            [GanttIssueKind.InvalidConstraint] = "タスク「{0}」の制約を読み取れないため、制約を無視しました",
            [GanttIssueKind.InvalidResourceParent] = "リソース「{0}」の親「{1}」が存在しないか、親子関係が循環しているため、最上位に移動しました",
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
            [GanttColumnKind.Slack] = "総余裕期間",
            [GanttColumnKind.BaselineStart] = "ベースライン開始日",
            [GanttColumnKind.BaselineFinish] = "ベースライン終了日",
            [GanttColumnKind.StartVariance] = "開始日の差異",
            [GanttColumnKind.FinishVariance] = "終了日の差異",
            [GanttColumnKind.Deadline] = "期限",
            [GanttColumnKind.Constraint] = "制約タイプ",
            [GanttColumnKind.ConstraintDate] = "制約の指定日",
            [GanttColumnKind.Calendar] = "タスクカレンダー",
            [GanttColumnKind.IgnoreResourceCalendars] = "リソースカレンダーを無視"
        },
        Violations = new Dictionary<GanttTaskEnd, string>
        {
            [GanttTaskEnd.Start] = "開始日が {0} より前です({1})",
            [GanttTaskEnd.Finish] = "終了日が {0} より前です({1})"
        },
        ConstraintViolations = new Dictionary<GanttConstraintType, string>
        {
            [GanttConstraintType.StartNoEarlierThan] = "開始日が {0} より前です({1})",
            [GanttConstraintType.StartNoLaterThan] = "開始日が {0} より後です({1})",
            [GanttConstraintType.FinishNoEarlierThan] = "終了日が {0} より前です({1})",
            [GanttConstraintType.FinishNoLaterThan] = "終了日が {0} より後です({1})",
            [GanttConstraintType.MustStartOn] = "開始日が {0} ではありません({1})",
            [GanttConstraintType.MustFinishOn] = "終了日が {0} ではありません({1})"
        },
        LateReasons = new Dictionary<GanttLateReason, string>
        {
            [GanttLateReason.Start] = "開始遅延",
            [GanttLateReason.Progress] = "進捗遅延",
            [GanttLateReason.Finish] = "終了遅延"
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
            ["Indent"] = "インデント",
            ["Outdent"] = "インデント解除",
            ["MoveUp"] = "上へ移動",
            ["MoveDown"] = "下へ移動",
            ["Link"] = "タスクのリンク",
            ["Unlink"] = "タスクのリンク解除",
            ["SetAuto"] = "自動スケジュール",
            ["SetManual"] = "手動スケジュール",
            ["Expand"] = "展開",
            ["Collapse"] = "折りたたむ",
            ["ExpandAll"] = "すべて展開",
            ["CollapseAll"] = "すべて折りたたむ",
            ["ExpandToLevel"] = "階層を指定して展開",
            ["TaskInformation"] = "タスク情報",
            ["MoveEarlier"] = "前へ移動",
            ["MoveLater"] = "後ろへ移動",
            ["EndEarlier"] = "終了日を前へ移動",
            ["EndLater"] = "終了日を後ろへ移動",
            ["ZoomIn"] = "拡大",
            ["ZoomOut"] = "縮小",
            ["ResetZoom"] = "既定の倍率",
            ["ZoomToFit"] = "全体を表示",
            ["ScrollToToday"] = "今日へスクロール",
            ["ScrollToTask"] = "タスクへスクロール",
            ["ScrollToStart"] = "先頭へスクロール",
            ["ScrollToEnd"] = "末尾へスクロール",
            ["SelectAll"] = "すべて選択",
            ["Reschedule"] = "再計算",
            ["EditDependency"] = "依存を編集",
            ["HideColumn"] = "列を非表示",
            ["ShowColumn"] = "列を表示",
            ["TaskPath"] = "タスクパス",
            ["CriticalPath"] = "クリティカルパス",
            ["Baseline"] = "ベースライン",
            ["SaveBaseline"] = "ベースラインの設定",
            ["ChangePreview"] = "変更プレビュー",
            ["ReapplyFilter"] = "絞り込みを再適用",
            ["ClearFilter"] = "絞り込みを解除",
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
        NewViolationsFormat = "{0} 件の違反が新たに発生します",
        LateFormat = "{0}({1})",
        BaselineFormat = "ベースライン: {0} – {1}(終了日の差異 {2})",
        MissedDeadlineFormat = "{0}({1}超過)",
        CellInputLabel = "セルの入力",
        UnreadCellsFormat = "{0} 個のセルを読み取れませんでした",
        DependencyTitle = "タスクの依存",
        PredecessorLabel = "先行",
        SuccessorLabel = "後続",
        TypeLabel = "依存の種類",
        LagLabel = "ラグ",
        DeleteText = "削除",
        OkText = "OK",
        CancelText = "キャンセル",
        ConfirmText = "確定",
        YesText = "はい",
        NoText = "いいえ",
        TotalRowName = "プロジェクト",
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
