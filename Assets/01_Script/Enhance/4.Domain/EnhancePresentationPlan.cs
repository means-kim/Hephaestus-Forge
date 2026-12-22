using System;

// 강화 결과를 화면이 재생할 연출로 바꾼다.
public class EnhancePresentationPlan
{
    private const string Stored = "stored";
    private const string Sold = "sold";

    public EnhancePresentationPlan(EnhanceResultDto result, EquipmentEvolutionDiff diff, int comboTier)
    {
        Result = result;
        ComboTier = comboTier;
        ResultType = GetResultType(result.InitialResult);
        Protection = GetProtection(result.Protection?.Type);
        // 최종 강화는 10단위 연출 대신 전용 연출을 쓴다.
        bool hasSpecial = !result.IsFinal && result.Special.Boundaries.Length > 0;
        HasSpecialBeforeStrike = hasSpecial && result.Special.IsPreStrike;
        HasSpecialOnReveal = hasSpecial && !result.Special.IsPreStrike;
        IsAutoStored = result.AutoAction?.Type == Stored;
        AutoSale = result.AutoAction?.Type == Sold ? result.AutoAction.Sale : null;
        EquipmentEffect = GetEquipmentEffect(diff);
    }

    public EnhanceResultDto Result { get; }

    public EnhanceResultType ResultType { get; }

    public ProtectionKind Protection { get; }

    // 콤보에 따른 연출 단계(0~4)
    public int ComboTier { get; }

    public bool HasSpecialBeforeStrike { get; }

    public bool HasSpecialOnReveal { get; }

    public bool IsAutoStored { get; }

    // 자동 판매하지 않았으면 null이다.
    public SellResponseDto AutoSale { get; }

    // 자동 판매 뒤의 새 장비 연출은 판매 연출이 재생한다.
    public EquipmentEffect EquipmentEffect { get; }

    // 10단위, 외형 진화, 최종 진화 연출
    public bool IsSpecial => HasSpecialBeforeStrike || HasSpecialOnReveal || IsEvolving;

    // 일반 결과는 연출이 끝나기 전에도 다음 입력을 받는다. 나머지는 연출이 끝날 때까지 입력과 B02를 멈춘다.
    public bool IsBlocking => IsSpecial || EquipmentEffect != EquipmentEffect.None || AutoSale != null;

    private bool IsEvolving => EquipmentEffect is EquipmentEffect.Evolution or EquipmentEffect.FinalEvolution;

    private EquipmentEffect GetEquipmentEffect(EquipmentEvolutionDiff diff)
    {
        // 연출할 때는 이미 새 장비가 모루 위에 있으므로 이전 장비의 외형 진화는 재생하지 않는다.
        if (Result.IsDestroyed || IsAutoStored)
        {
            return EquipmentEffect.NewEquipment;
        }

        return AutoSale != null
            ? EquipmentEffect.None
            : diff.GetEffect(Result.Evolution.FirstReachedIndices, Result.Special.Boundaries);
    }

    private static EnhanceResultType GetResultType(string value)
    {
        return value switch
        {
            "great_success" => EnhanceResultType.GreatSuccess,
            "success" => EnhanceResultType.Success,
            "failure" => EnhanceResultType.Failure,
            "slip" => EnhanceResultType.Slip,
            "great_failure" => EnhanceResultType.GreatFailure,
            "destroy" => EnhanceResultType.Destruction,
            _ => throw new ArgumentException($"알 수 없는 강화 결과입니다: {value}")
        };
    }

    private static ProtectionKind GetProtection(string type)
    {
        return type switch
        {
            null => ProtectionKind.None,
            "full" => ProtectionKind.FullProtection,
            "replace_drop" => ProtectionKind.DropReplacement,
            "drop_nullify" => ProtectionKind.DropNullified,
            _ => throw new ArgumentException($"알 수 없는 보호 종류입니다: {type}")
        };
    }
}
