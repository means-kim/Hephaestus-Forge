// 최초 지급 단계를 넘긴 장비만 보상을 받는다. 그대로이면 무상 판매다.
public static class SaleKindJudge
{
    public static bool IsNormal(EquipmentInstance equipment)
    {
        return equipment.CurrentLevel > equipment.InitialLevel;
    }
}
