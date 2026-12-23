using System;
using System.Collections.Generic;
using System.Linq;

// 한 종을 처음 등록해 얻은 영구 성장 보상을 도감 상세 문장으로 바꾼다. 완성 보상은 넣지 않는다.
public static class CodexRegistrationReward
{
    public static string Describe(CodexItemDto item, IReadOnlyCollection<CodexItemDto> items, CodexConfigDto config)
    {
        return item.Category switch
        {
            // 장비의 시작 골드는 기본 정보 줄에 이미 표시한다.
            "equipment" => null,
            "relic" => $"등록 보상 · 희귀 확률 +{Share(item.RareWeight, items.Sum(i => i.RareWeight), config.RareCap):0.00}%p"
                + $" · 전설 확률 +{Share(item.LegendaryWeight, items.Sum(i => i.LegendaryWeight), config.LegendaryCap):0.00}%p",
            "synergy" => $"등록 보상 · 시작 에테르 +{config.SynergyEther}개",
            "buff" => $"등록 보상 · 버프 지속 효과 +{config.BuffBonus * 100:0.##}%",
            _ => throw new ArgumentException(nameof(item))
        };
    }

    // 전체 가중치에서 이 유물이 차지하는 몫을 최대 증가량에 곱한다.
    private static decimal Share(int weight, int total, decimal cap)
    {
        return total > 0 ? 100m * weight / total * cap : 0;
    }
}
