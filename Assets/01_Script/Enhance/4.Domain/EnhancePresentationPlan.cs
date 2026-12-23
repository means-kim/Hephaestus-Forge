using System;
using System.Collections.Generic;
using System.Linq;

// 강화 결과를 화면이 재생할 연출로 바꾼다.
public class EnhancePresentationPlan
{
    private const string Stored = "stored";
    private const string Sold = "sold";
    private const string ComboKeepSynergy = "S06";

    public EnhancePresentationPlan(
        EnhanceResultDto result, EquipmentEvolutionDiff diff, int comboTier, int previousTier = 0, string requestId = null)
    {
        RequestId = requestId;
        Result = result;
        ComboTier = comboTier;
        PreviousTier = previousTier;
        ResultType = GetResultType(result.InitialResult);
        Protection = GetProtection(result.Protection?.Type);
        // 최종 강화는 10단위 연출 대신 전용 연출을 쓴다.
        bool hasSpecial = !result.IsFinal && result.Special.Boundaries.Length > 0;
        HasSpecialBeforeStrike = hasSpecial && result.Special.IsPreStrike;
        AttemptBoundary = result.LevelBefore + 1;
        ReachedBoundary = hasSpecial ? result.Special.Boundaries.Max() : 0;
        // 도전한 구간을 넘어 더 오른 구간은 타격 전에 알리지 않고 결과와 함께 보여 준다.
        bool isJumped = !HasSpecialBeforeStrike || ReachedBoundary > AttemptBoundary;
        HasSpecialOnReveal = hasSpecial && isJumped;
        IsAutoStored = result.AutoAction?.Type == Stored;
        AutoSale = result.AutoAction?.Type == Sold ? result.AutoAction.Sale : null;
        EquipmentEffect = GetEquipmentEffect(diff);
        TriggeredSynergyIds = GetTriggeredSynergyIds().Distinct().ToList();
    }

    // 동일 응답의 재전송도 같은 ID로 게임필에 전달한다.
    public string RequestId { get; }

    // 같은 응답을 다시 역직렬화하면 객체는 달라도 요청 ID는 그대로다.
    public bool IsSameRequest(EnhancePresentationPlan other)
    {
        return other == this || (!string.IsNullOrEmpty(RequestId) && other?.RequestId == RequestId);
    }

    public EnhanceResultDto Result { get; }

    public EnhanceImpact Impact => EnhanceImpactSelector.Select(ResultType, Result);

    public EnhanceResultType ResultType { get; }

    public ProtectionKind Protection { get; }

    public int PreviousTier { get; }

    public int EntryTier => global::ComboTier.Entry(PreviousTier, ComboTier, ComboEffectTier > 0);

    public bool BreakCombo => global::ComboTier.Breaks(Result.PreviousCombo, Result.NewCombo);

    // 현재 회차의 표시 구간
    public int ComboTier { get; }

    // 방어로 유지되거나 실패로 일부 남은 콤보에는 성공 강조를 붙이지 않는다.
    public int ComboEffectTier => Protection == ProtectionKind.None && IsSuccess ? ComboTier : 0;

    // 앞선 타격의 구간 진입 강조가 끝나기 전에 같은 구간에서 또 성공했으면 강조를 이어 간다.
    public bool ContinuesEntry(EnhancePresentationPlan entry)
    {
        return EntryTier == 0 && ComboEffectTier == entry.EntryTier;
    }

    private bool IsSuccess => ResultType is EnhanceResultType.Success or EnhanceResultType.GreatSuccess;

    public bool HasSpecialBeforeStrike { get; }

    public bool HasSpecialOnReveal { get; }

    // 타격 전 연출에 쓰는, 이번에 도전한 단계
    public int AttemptBoundary { get; }

    // 결과 공개 연출에 쓰는, 이번에 통과한 가장 높은 10단위
    public int ReachedBoundary { get; }

    public bool IsAutoStored { get; }

    // 자동 판매하지 않았으면 null이다.
    public SellResponseDto AutoSale { get; }

    // 자동 판매 뒤의 새 장비 연출은 판매 연출이 재생한다.
    public EquipmentEffect EquipmentEffect { get; }

    // 이번 강화에서 실제로 발동한 시너지. 늘 적용되는 능력치는 넣지 않는다.
    public IReadOnlyList<string> TriggeredSynergyIds { get; }

    // 10단위, 외형 진화, 최종 진화 연출
    public bool IsSpecial => HasSpecialBeforeStrike || HasSpecialOnReveal || IsEvolving;

    // 일반 결과는 연출이 끝나기 전에도 다음 입력을 받는다. 나머지는 연출이 끝날 때까지 입력과 B02를 멈춘다.
    public bool IsBlocking => Result.IsFinal || HasBlockingEffect;

    private bool HasBlockingEffect => IsSpecial || HasEquipmentEffect;

    private bool HasEquipmentEffect => EquipmentEffect != EquipmentEffect.None || AutoSale != null;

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

    private IEnumerable<string> GetTriggeredSynergyIds()
    {
        foreach (PendingEffectDto effect in Result.SynergyChanges?.Granted ?? Array.Empty<PendingEffectDto>())
        {
            yield return effect.SourceSynergyId;
        }

        // 일반 실패에도 콤보가 남는 것은 영원의 망치질뿐이다.
        if (ResultType == EnhanceResultType.Failure && Result.NewCombo > 0)
        {
            yield return ComboKeepSynergy;
        }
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
