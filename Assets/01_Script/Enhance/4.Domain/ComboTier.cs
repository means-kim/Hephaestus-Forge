using System.Collections.Generic;
using System.Linq;

// 회차의 밸런스 버전을 그대로 사용한다. 구버전에 없는 구간을 보충하지 않는다.
public static class ComboTier
{
    public const int Platinum = 6;

    public static EnhanceComboTierDto[] Read(BalanceRuleSet rules)
    {
        return rules.GetAll(EnhanceConfigDto.SystemType, EnhanceComboTierDto.ContentId)
            .Select(BalanceRuleSet.Read<EnhanceComboTierDto>).ToArray();
    }

    public static int Get(IEnumerable<EnhanceComboTierDto> tiers, int combo)
    {
        return tiers.Where(tier => tier.MinCombo <= combo).Max(tier => tier.Tier);
    }

    public static int Entry(int previous, int current, bool success)
    {
        return success && current > previous ? current : 0;
    }

    // 교체와 복원은 강화 결과를 만들지 않아 파쇄 대상이 아니다.
    public static bool Breaks(int previousCombo, int newCombo)
    {
        return previousCombo > 0 && newCombo == 0;
    }
}
