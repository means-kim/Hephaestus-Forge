// 본편 회상은 이번 회차를 포함한 누적 기록과 종료 당시의 도감을 사용한다.
public class EndingPlayback
{
    public EndingPlayback(RunResultSummary summary)
    {
        var totals = summary.Report.FinalState.Statistics;
        RunId = summary.Report.RunId;
        Phase = summary.Report.EndingPhase;
        Attempts = totals.TotalAttempts;
        Destroyed = totals.TotalDestructions;
        TotalPlayMs = totals.TotalPlayMs;
        CollectionPercent = summary.CollectionPercent.Value;
        Categories = summary.NewCategories;
        Full = summary.CompletedCodex;
    }

    public string RunId { get; }
    public string Phase { get; }
    public long Attempts { get; }
    public long Destroyed { get; }
    public long TotalPlayMs { get; }
    public decimal CollectionPercent { get; }
    public string[] Categories { get; }
    public bool Full { get; }
}
