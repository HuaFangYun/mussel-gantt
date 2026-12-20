namespace MusselGantt;

public sealed class LanguageTests
{
    [Theory]
    [InlineData("ja-JP", "依存が循環します")]
    [InlineData("en-US", "This would create a circular dependency.")]
    [InlineData("fr-FR", "This would create a circular dependency.")]
    public void TextsFollowTheUserInterfaceCulture(string culture, string expected)
    {
        using var scope = new UiCultureScope(culture);

        Assert.Equal(expected, MusselGanttOptions.Default.Localize(new GanttReason(GanttReasonKind.Cycle)).Message);
    }

    [Fact]
    public void ArgumentsAreFilledIn()
    {
        using var scope = new UiCultureScope("en-US");

        Assert.Equal("Task 12 doesn't exist.", MusselGanttOptions.Default.Localize(new GanttReason(GanttReasonKind.MissingTask) { Arguments = ["12"] }).Message);
        Assert.Equal("The ID 'a' is duplicated.", MusselGanttOptions.Default.Localize(new GanttIssue(GanttIssueSeverity.Error, GanttIssueKind.DuplicateId, null) { Arguments = ["a"] }).Message);
        Assert.Equal("Mine", MusselGanttOptions.Default.Localize(new GanttReason(GanttReasonKind.App, "Mine")).Message);
    }

    [Fact]
    public void FormatsFollowTheGivenCulture()
    {
        var japanese = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("ja-JP"));
        var british = MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo("en-GB"));

        Assert.Equal(("日", "暦日", ","), (japanese.WorkingDayUnit, japanese.CalendarDayUnit, japanese.ListSeparator));
        Assert.Equal([",", "、", ";"], japanese.ListSeparators);
        Assert.Equal(("d", "ed"), (british.WorkingDayUnit, british.CalendarDayUnit));
    }

    [Fact]
    public void AppLanguagesFallBackToEnglishForMissingItems()
    {
        var options = new MusselGanttOptions
        {
            Cultures =
            {
                ["de"] = new GanttTexts
                {
                    Reasons = new Dictionary<GanttReasonKind, string> { [GanttReasonKind.Cycle] = "Zyklus" },
                    WorkingDayUnit = "T",
                    CalendarDayUnit = string.Empty
                }
            }
        };
        using var scope = new UiCultureScope("de-DE");

        var german = options.LanguageFor(CultureInfo.GetCultureInfo("de-DE"));

        Assert.Equal(("T", "ed"), (german.WorkingDayUnit, german.CalendarDayUnit));
        Assert.Equal("Zyklus", options.Localize(new GanttReason(GanttReasonKind.Cycle)).Message);
        Assert.Equal("The change was canceled.", options.Localize(new GanttReason(GanttReasonKind.Canceled)).Message);
    }

    [Fact]
    public void BuiltInTextsCanBeReplaced()
    {
        var options = new MusselGanttOptions { Cultures = { ["ja"] = Languages.Japanese.JapaneseTexts.Default with { WorkingDayUnit = "営業日" } } };

        Assert.Equal("営業日", options.LanguageFor(CultureInfo.GetCultureInfo("ja-JP")).WorkingDayUnit);
    }

    [Theory]
    [InlineData("ja-JP", "タスク名", "プロジェクト")]
    [InlineData("en-US", "Task Name", "Project")]
    [InlineData("fr-FR", "Task Name", "Project")]
    public void LabelsFollowTheGivenCulture(string culture, string name, string total)
    {
        var info = CultureInfo.GetCultureInfo(culture);

        Assert.Equal((name, total), (MusselGanttOptions.Default.ColumnName(GanttColumnKind.Name, info), MusselGanttOptions.Default.TotalRowName(info)));
        Assert.Equal(culture == "ja-JP" ? "開始日が {0} より前です({1})" : "The start date is before {0} ({1}).", MusselGanttOptions.Default.ViolationText(GanttTaskEnd.Start, info));
    }

    [Fact]
    public void EveryKindHasEnglishAndJapaneseTexts()
    {
        foreach (var texts in new[] { GanttTexts.English, Languages.Japanese.JapaneseTexts.Default })
        {
            Assert.All(Enum.GetValues<GanttReasonKind>().Where(static x => x != GanttReasonKind.App), x => Assert.True(texts.Reasons.ContainsKey(x), x.ToString()));
            Assert.All(Enum.GetValues<GanttIssueKind>(), x => Assert.True(texts.Issues.ContainsKey(x), x.ToString()));
            Assert.All(Enum.GetValues<GanttColumnKind>().Where(static x => x != GanttColumnKind.Custom), x => Assert.True(texts.Columns.ContainsKey(x), x.ToString()));
            Assert.All(Enum.GetValues<GanttTaskEnd>(), x => Assert.True(texts.Violations.ContainsKey(x), x.ToString()));
            Assert.All(Enum.GetValues<GanttLateReason>(), x => Assert.True(texts.LateReasons.ContainsKey(x), x.ToString()));
            Assert.All(new[] { texts.TotalRowName, texts.DateWithDayFormat, texts.YearFormat, texts.YearMonthFormat, texts.MonthFormat, texts.QuarterFormat, texts.WeekFormat }, static x => Assert.False(String.IsNullOrEmpty(x)));
            Assert.All(Enum.GetValues<GanttDependencyType>(), x => Assert.True(texts.DependencyTypes.ContainsKey(x), x.ToString()));
            Assert.Equal(GanttTexts.English.Commands.Keys.Order(StringComparer.Ordinal), texts.Commands.Keys.Order(StringComparer.Ordinal));
            Assert.All(new[] { texts.ShowColumnFormat, texts.DependencyTitle, texts.PredecessorLabel, texts.SuccessorLabel, texts.TypeLabel, texts.LagLabel, texts.DeleteText, texts.OkText, texts.CancelText, texts.ConfirmText }, static x => Assert.False(String.IsNullOrEmpty(x)));
            Assert.All(Enum.GetValues<GanttTaskMode>(), x => Assert.True(texts.Modes.ContainsKey(x), x.ToString()));
            Assert.All(Enum.GetValues<GanttConstraintType>(), x => Assert.True(texts.ConstraintTypes.ContainsKey(x) && texts.ConstraintViolations.ContainsKey(x), x.ToString()));
            Assert.All(new[] { texts.UnreadCellsFormat, texts.TodayText, texts.PushedTasksFormat, texts.LateFormat, texts.CellInputLabel, texts.BaselineFormat, texts.MissedDeadlineFormat, texts.ChangePreviewFormat, texts.NewViolationsFormat }, static x => Assert.False(String.IsNullOrEmpty(x)));
        }
    }

    [Fact]
    public void MenuItemsUseTheTextOfTheUserInterfaceLanguage()
    {
        var item = new GanttMenuItem { Name = "note", Text = "Add note", Texts = { ["ja"] = "メモを足す" } };

        Assert.Equal("メモを足す", item.TextFor(CultureInfo.GetCultureInfo("ja-JP")));
        Assert.Equal("Add note", item.TextFor(CultureInfo.GetCultureInfo("en-US")));
    }
}
