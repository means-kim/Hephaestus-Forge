// 장비 상태에 따라 할 수 있는 행동을 정한다. 최종 판단은 서버가 한다.
public static class EquipmentActionPolicy
{
    private const int FinalLevel = 100;

    public static bool CanEnhance(EquipmentInstance equipment)
    {
        return equipment.Location == EquipmentLocation.Active && equipment.CurrentLevel < FinalLevel;
    }

    // 판매, 보관, 교체는 100강만 막는다.
    public static bool CanSellOrStore(EquipmentInstance equipment)
    {
        return equipment.CurrentLevel < FinalLevel;
    }
}
