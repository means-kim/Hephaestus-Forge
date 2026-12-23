// 요청을 보내기 전에 클라이언트가 아는 조건을 검사한다. 골드는 서버 미리보기로만 판단한다.
public static class EnhanceGate
{
    // 장비와 미리보기가 순차 반영되는 동안 이전 장비의 비용이나 최종 도전을 사용하지 않는다.
    public static bool Matches(EquipmentInstance active, EnhancePreviewDto preview, bool isFinal)
    {
        if (active == null || preview == null)
        {
            return false;
        }
        if (isFinal ? active.CurrentLevel != 99 : active.CurrentLevel >= 99)
        {
            return false;
        }
        // ID가 없는 축약 미리보기는 기존 단계·정지 상태 판정을 유지한다.
        if (preview.EquipmentId == System.Guid.Empty)
        {
            return true;
        }
        if (preview.EquipmentId != active.InstanceId || preview.Level != active.CurrentLevel)
        {
            return false;
        }
        return preview.IsFinal == isFinal;
    }

    public static EnhanceBlock Judge(EnhanceState state, EnhanceState required, EnhancePreviewDto preview, bool isBlockedByOthers)
    {
        if (state != required || isBlockedByOthers)
        {
            return EnhanceBlock.Unavailable;
        }

        if (preview == null)
        {
            return EnhanceBlock.Unavailable;
        }

        return preview.IsAffordable ? EnhanceBlock.None : EnhanceBlock.InsufficientGold;
    }
}
