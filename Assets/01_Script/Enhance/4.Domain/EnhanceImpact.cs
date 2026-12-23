// 서버의 여섯 판정은 그대로 두고 실제 적용된 보호와 보장만 구별한다.
public enum EnhanceImpact
{
    Success,
    GreatSuccess,
    Failure,
    Slip,
    GreatFailure,
    Destruction,
    Protection,
    Guaranteed
}

public static class EnhanceImpactSelector
{
    public static EnhanceImpact Select(EnhanceResultType type, EnhanceResultDto result)
    {
        if (result.IsDestroyed)
        {
            return EnhanceImpact.Destruction;
        }

        if (result.Protection?.Type != null || type == EnhanceResultType.Destruction)
        {
            return EnhanceImpact.Protection;
        }

        return type switch
        {
            EnhanceResultType.GreatSuccess => EnhanceImpact.GreatSuccess,
            EnhanceResultType.Failure => EnhanceImpact.Failure,
            EnhanceResultType.Slip => EnhanceImpact.Slip,
            EnhanceResultType.GreatFailure => EnhanceImpact.GreatFailure,
            _ => Guaranteed(result) ? EnhanceImpact.Guaranteed : EnhanceImpact.Success
        };
    }

    private static bool Guaranteed(EnhanceResultDto result)
    {
        if (result.IsTutorialAdjusted)
        {
            return true;
        }
        foreach (BuffEventDto item in result.BuffEvents ?? System.Array.Empty<BuffEventDto>())
        {
            if (item.Type == "consume" && item.BuffId == "B05")
            {
                return true;
            }
        }
        return false;
    }
}
