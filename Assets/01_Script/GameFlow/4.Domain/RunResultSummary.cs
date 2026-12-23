using System;
using System.Linq;

// 종료 시점의 고정값만 사용한다. 현재 도감이나 다음 회차의 통계는 읽지 않는다.
public class RunResultSummary
{
    public RunResultSummary(RunResultDto report)
    {
        Report = report;
        var before = report.InitialGrowth;
        var next = report.FinalState.CodexGrowth;
        Gold = new RunGrowthChange(before.GoldBonus, next.GoldBonus);
        Ether = new RunGrowthChange(before.EtherBonus, next.EtherBonus);
        FreeRefresh = new RunGrowthChange(before.FreeRefreshMax, next.FreeRefreshMax);
        RarePoints = new RunGrowthChange(before.RareBonus * 100, next.RareBonus * 100);
        LegendaryPoints = new RunGrowthChange(before.LegendaryBonus * 100, next.LegendaryBonus * 100);
        BuffPercent = new RunGrowthChange(before.BuffBonus * 100, next.BuffBonus * 100);
        NewEntries = next.Registered - before.Registered;
        CollectionPercent = next.Target > 0 ? 100m * next.Registered / next.Target : null;
        NewCategories = (next.CompletedCategories ?? Array.Empty<string>())
            .Except(before.CompletedCategories ?? Array.Empty<string>()).ToArray();
        CompletedCodex = next.IsComplete && !before.IsComplete;
    }

    public RunResultDto Report { get; }
    public int HighestLevel => Report.FinalState.HighestLevel;
    public long ElapsedMs => Report.ElapsedMs;
    public long Attempts => Report.Statistics.AttemptCount;
    public bool CanChoose => Report.EndingPhase == "result";
    public RunGrowthChange Gold { get; }
    public RunGrowthChange Ether { get; }
    public RunGrowthChange FreeRefresh { get; }
    public RunGrowthChange RarePoints { get; }
    public RunGrowthChange LegendaryPoints { get; }
    public RunGrowthChange BuffPercent { get; }
    public int NewEntries { get; }
    public decimal? CollectionPercent { get; }
    public string[] NewCategories { get; }
    public bool CompletedCodex { get; }
}
