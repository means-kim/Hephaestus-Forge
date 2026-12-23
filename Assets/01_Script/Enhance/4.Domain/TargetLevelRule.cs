using System.Collections.Generic;
using System.Linq;

// 자동 보관 목표의 범위와 자동 판매 안내 여부를 정한다.
public static class TargetLevelRule
{
    public static bool IsValid(EnhanceConfigDto config, int level)
    {
        return level >= config.MinTargetLevel && level <= config.MaxTargetLevel;
    }

    // 범위의 끝에서는 더 바깥으로 가는 버튼을 누를 수 없다.
    public static bool CanStep(EnhanceConfigDto config, int level, int amount)
    {
        return amount < 0 ? level > config.MinTargetLevel : level < config.MaxTargetLevel;
    }

    // 보관함이 가득 차면 목표에 닿은 장비를 자동으로 판다. 99강은 팔지 않고 멈춘다.
    public static bool WarnsAutoSale(EnhanceConfigDto config, int level, IReadOnlyList<EquipmentInstance> storage)
    {
        return level < config.MaxTargetLevel && storage.All(item => item != null);
    }
}
