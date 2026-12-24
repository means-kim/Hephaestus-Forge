using System;
using System.Linq;

public class RunResultText
{
    private readonly RunResultSummary _summary;

    public RunResultText(RunResultSummary summary)
    {
        _summary = summary;
    }

    public string Title => _summary.Report.Status switch
    {
        "cleared" => "신화의 완성",
        "abandoned" => "도전 포기",
        _ => "불꽃이 꺼졌다"
    };

    public string Headline =>
        $"최고 강화  {Record("highest_level", $"+{_summary.HighestLevel}")}\n" +
        $"전체 플레이 시간  {Clock(_summary.ElapsedMs)}\n총 강화  {_summary.Attempts:N0}회";

    public string Details()
    {
        var stats = _summary.Report.Statistics;
        var lifetime = _summary.Report.FinalState.Statistics;
        string sale = lifetime == null ? "—" : Record("highest_sale_price", $"{lifetime.HighestSalePrice:N0} G");
        return $"일반 성공  {stats.SuccessCount:N0}   대성공  {stats.GreatSuccessCount:N0}\n" +
            $"일반 실패  {stats.FailureCount:N0}   미끄러짐  {stats.SlipCount:N0}\n" +
            $"장비 파괴  {stats.DestructionCount:N0}   파괴 방어  {stats.ProtectionCount:N0}\n" +
            $"최대 콤보  {Record("max_combo", stats.MaxCombo.ToString("N0"))}\n" +
            $"역대 최고 판매가  {sale}\n\n이번 회차 재화\n" +
            $"획득 골드  {GoldFormatter.Format(stats.RunGoldEarned)}\n" +
            $"소비 골드  {GoldFormatter.Format(stats.RunGoldSpent)}\n" +
            $"획득 에테르  {EtherFormatter.Format(stats.RunEtherEarned)}\n" +
            $"소비 에테르  {EtherFormatter.Format(stats.RunEtherSpent)}";
    }

    public string Growth() =>
        "영구 성장   이전 / 증가 / 다음 게임\n" +
        Row("시작 골드 보너스", _summary.Gold, "G") +
        Row("시작 에테르 보너스", _summary.Ether, "개") +
        Row("무료 갱신", _summary.FreeRefresh, "회") +
        Row("희귀", _summary.RarePoints, "%p") +
        Row("전설", _summary.LegendaryPoints, "%p") +
        Row("버프 지속", _summary.BuffPercent, "%");

    public string Ending(Func<string, string> relic, Func<string, string> synergy)
    {
        var run = _summary.Report;
        if (run.Status != "cleared")
        {
            return "";
        }
        var state = run.FinalState;
        string time = run.ClearMs is long ms ? Record("fastest_clear_ms", Clock(ms)) : "—";
        string percent = _summary.CollectionPercent is decimal value ? $"{value:0.##}%" : "—";
        var ids = (state.Relics ?? Array.Empty<UserRelicDto>()).Select(item => item?.RelicId).ToArray();
        string complete = _summary.CompletedCodex ? " · 전체 완성" : "";
        return $"+100 초심   엔딩 달성  {time}\n" +
            $"최종 시도  {run.Statistics.FinalAttemptCount:N0}   +99 실제 파괴  {run.Statistics.FinalDestructionCount:N0}\n" +
            $"보유 유물  {Names(ids, relic)}\n활성 시너지  {Names(state.ActiveSynergies, synergy)}\n" +
            $"도감 신규 등록  {_summary.NewEntries}종   전체 수집률  {percent}{complete}\n" +
            $"새 완성 분류  {Names(_summary.NewCategories, CategoryName)}";
    }

    internal static string CategoryName(string id) => id switch
    {
        "equipment" => "장비",
        "relic" => "유물",
        "synergy" => "유물 시너지",
        "buff" => "버프",
        _ => id
    };

    private static string Name(string id, Func<string, string> lookup)
    {
        // 과거 회차의 ID가 현재 기획 데이터에 없으면 조회 UseCase의 First가 실패한다.
        try
        {
            string name = lookup?.Invoke(id);
            return string.IsNullOrWhiteSpace(name) ? id : name;
        }
        catch (InvalidOperationException)
        {
            return id;
        }
    }

    private static string Names(string[] ids, Func<string, string> lookup)
    {
        var names = (ids ?? Array.Empty<string>()).Where(id => !string.IsNullOrEmpty(id))
            .Select(id => Name(id, lookup));
        string result = string.Join(", ", names);
        return result.Length == 0 ? "없음" : result;
    }

    private string Record(string key, string text)
    {
        var records = _summary.Report.FinalState.NewRecords;
        return records?.Contains(key) == true ? $"<color=#FFD361>{text} NEW RECORD</color>" : text;
    }

    private static string Row(string label, RunGrowthChange change, string unit) =>
        $"{label}  {change.Before:0.##}{unit} / {change.Increase:+0.##;-0.##;0}{unit} / {change.Next:0.##}{unit}\n";

    private static string Clock(long ms) =>
        $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00}.{ms % 1000:000}";
}
