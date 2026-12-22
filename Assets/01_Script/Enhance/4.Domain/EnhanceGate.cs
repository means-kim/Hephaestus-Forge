// 요청을 보내기 전에 클라이언트가 아는 조건을 검사한다. 골드는 서버 미리보기로만 판단한다.
public static class EnhanceGate
{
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
