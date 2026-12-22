// 가장 높은 단계와 사라질 효과로 수동 판매의 확인 방식을 정한다. 자동 판매는 확인하지 않는다.
public static class SaleConfirmPolicy
{
    public static SaleConfirmLevel Judge(SellConfigDto config, int highestLevel, bool hasLostEffect)
    {
        if (highestLevel > config.MaxSellLevel)
        {
            return SaleConfirmLevel.Blocked;
        }

        if (highestLevel >= config.SpecialConfirmLevel)
        {
            return SaleConfirmLevel.SpecialWarning;
        }

        return hasLostEffect || highestLevel >= config.ConfirmLevel ? SaleConfirmLevel.Confirm : SaleConfirmLevel.None;
    }
}
