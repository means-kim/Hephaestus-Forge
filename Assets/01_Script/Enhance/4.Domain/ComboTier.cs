using System.Collections.Generic;
using System.Linq;

// 콤보로 연출 단계(0~4)를 정한다.
public static class ComboTier
{
    public static int Get(IEnumerable<EnhanceComboTierDto> tiers, int combo)
    {
        return tiers.Where(tier => tier.MinCombo <= combo).Max(tier => tier.Tier);
    }
}
