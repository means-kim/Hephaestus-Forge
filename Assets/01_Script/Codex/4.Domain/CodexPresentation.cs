using System.Collections.Generic;
using System.Linq;

public class CodexPresentation
{
    private double? _lastVisible;
    private double _elapsed;

    public string[] RegisteredIds { get; set; }
    public string[] Categories { get; set; }
    public bool Complete { get; set; }
    public float Seconds { get; set; }
    public CodexGrowthDto Growth { get; set; }
    public string CompletionText { get; private set; } = "";
    public bool Blocking => Complete || Categories.Length > 0;

    // 이번에 완성한 분류와 전체의 추가 보상을 한 연출에 모은다. 누적 보상과 달리 종류별 등록 보상은 넣지 않는다.
    internal void DescribeCompletion(CodexConfigDto config)
    {
        var rewards = new List<string>();
        foreach (string category in Categories)
        {
            rewards.Add(category switch
            {
                "equipment" => $"장비 완성 · 시작 골드 +{config.EquipmentGold}",
                "relic" => $"유물 완성 · 무료 갱신 +{config.RelicRefresh}회",
                "synergy" => $"시너지 완성 · 시작 에테르 +{config.SynergyCompletionEther}",
                "buff" => $"버프 완성 · 지속 효과 +{config.BuffCompletionBonus * 100:0.##}%",
                _ => throw new System.ArgumentException(nameof(category))
            });
        }
        if (Complete)
        {
            rewards.Add($"전체 완성 · 시작 골드 +{config.CompleteGold} · 무료 갱신 +{config.CompleteRefresh}회");
        }

        // 분류가 여럿이면 한 줄에 두 개씩 묶어 보상 칸을 넘지 않게 한다.
        var lines = rewards.Select((text, index) => (text, index)).GroupBy(row => row.index / 2)
            .Select(row => string.Join("  /  ", row.Select(reward => reward.text)));
        string message = Complete
            ? "“수없이 두드리고, 부수고, 다시 벼렸다.\n이제야 이 책의 마지막 장을 채울 수 있겠군.” — 헤파이스토스\n" : "";
        CompletionText = message + string.Join("\n", lines);
    }

    // 탭이 숨겨진 동안 프레임이 한 번도 오지 않아도 복귀 시 남은 구간을 재생한다.
    public float FractionAt(double now, bool visible)
    {
        if (visible && _lastVisible.HasValue)
        {
            _elapsed += System.Math.Max(0, now - _lastVisible.Value);
        }
        _lastVisible = visible ? now : null;
        return (float)(_elapsed / Seconds);
    }
}
