using NUnit.Framework;

public class RunResultTextTests
{
    private static RunResultDto Sample() => new RunResultDto
    {
        Status = "cleared",
        ElapsedMs = 90000000,
        ClearMs = 81234,
        Statistics = new RunStatisticsDto
        {
            FinalAttemptCount = 9,
            FinalDestructionCount = 2,
            DestructionCount = 19,
            MaxCombo = 4
        },
        InitialGrowth = new CodexGrowthDto { GoldBonus = 50 },
        FinalState = new RunFinalStateDto
        {
            HighestLevel = 100,
            CodexGrowth = new CodexGrowthDto { GoldBonus = 350, Registered = 55, Target = 55 },
            ActiveSynergies = new[] { "S01" },
            NewRecords = new[] { "max_combo" }
        }
    };

    [Test]
    public void OnlyServerMarkedValuesAreGold()
    {
        var report = Sample();
        var text = new RunResultText(new RunResultSummary(report));
        StringAssert.Contains("25:00:00.000", text.Headline);
        StringAssert.DoesNotContain("NEW RECORD", text.Headline);
        StringAssert.Contains("<color=#FFD361>4 NEW RECORD</color>", text.Details());
        StringAssert.Contains("50G / +300G / 350G", text.Growth());
    }

    [TestCase("game_over")]
    [TestCase("cleared")]
    [TestCase("abandoned")]
    public void DetailsUseRunCurrencyTotalsInsteadOfFinalBalance(string status)
    {
        var report = Sample();
        report.Status = status;
        report.Statistics.RunGoldEarned = 1255099;
        report.Statistics.RunGoldSpent = 5000000000L;
        report.Statistics.RunEtherEarned = 1250;
        report.Statistics.RunEtherSpent = 1102;
        report.FinalState.Gold = 77;
        report.FinalState.Ether = 8;

        var details = new RunResultText(new RunResultSummary(report)).Details();
        StringAssert.Contains("획득 골드  125.50만 G", details);
        StringAssert.Contains("소비 골드  50.00억 G", details);
        StringAssert.Contains("획득 에테르  1,250", details);
        StringAssert.Contains("소비 에테르  1,102", details);
    }

    // 포기와 재조회 응답에는 누계가 없다. 0이나 회차 값으로 채우지 않는다.
    [Test]
    public void MissingLifetimeTotalsStayBlank()
    {
        var report = Sample();
        report.Status = "abandoned";
        report.FinalState.Statistics = null;
        report.FinalState.NewRecords = new[] { "highest_sale_price" };
        var details = new RunResultText(new RunResultSummary(report)).Details();
        StringAssert.Contains("역대 최고 판매가  —\n", details);
        StringAssert.DoesNotContain("NEW RECORD", details);
    }

    [Test]
    public void ClearUsesFinalDestructionsAndSeparateClock()
    {
        var text = new RunResultText(new RunResultSummary(Sample()));
        string ending = text.Ending(null, id => "신화");
        StringAssert.Contains("00:01:21.234", ending);
        StringAssert.Contains("+99 실제 파괴  2", ending);
        StringAssert.Contains("신화", ending);
        StringAssert.Contains("100%", ending);
        StringAssert.DoesNotContain("NEW RECORD", ending);
    }

    [Test]
    public void MissingContentKeepsResultReadable()
    {
        var report = Sample();
        report.FinalState.Relics = new[] { new UserRelicDto { RelicId = "R01" } };
        report.FinalState.CodexGrowth.CompletedCategories = new[] { "buff", "equipment" };
        var text = new RunResultText(new RunResultSummary(report));
        string ending = text.Ending(id => throw new System.InvalidOperationException(), id => "");
        StringAssert.Contains("보유 유물  R01", ending);
        StringAssert.Contains("활성 시너지  S01", ending);
        StringAssert.Contains("새 완성 분류  버프, 장비", ending);
    }

    [Test]
    public void RedrawAndOldFailuresDoNotUnlockPendingChoice()
    {
        var choice = new ResultChoice();
        Assert.IsFalse(choice.TryBegin());
        choice.Show("first");
        Assert.IsTrue(choice.TryBegin());
        choice.Show("first");
        Assert.IsFalse(choice.TryBegin());
        choice.Show("second");
        Assert.IsTrue(choice.TryBegin());
        choice.Failed("first");
        Assert.IsFalse(choice.TryBegin());
        choice.Failed("second");
        Assert.IsTrue(choice.TryBegin());
        choice.Show(null);
        choice.Failed("second");
        Assert.IsFalse(choice.TryBegin());
    }

    [TestCase("abandoned", "도전 포기")]
    [TestCase("game_over", "불꽃이 꺼졌다")]
    public void OtherOutcomesHideMyth(string status, string title)
    {
        var report = Sample();
        report.Status = status;
        var text = new RunResultText(new RunResultSummary(report));
        Assert.AreEqual(title, text.Title);
        Assert.AreEqual("", text.Ending(null, null));
    }
}
