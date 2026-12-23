using System;
using Cysharp.Threading.Tasks;

// 강화 결과의 타격, 결과, 특수 구간, 장비, 판매 연출을 순서대로 화면에 요청한다.
public class PlayEnhanceEffectUseCase
{
    private readonly EnhanceManager _enhanceManager;
    private readonly CurrencyManager _currencyManager;
    private readonly SellManager _sellManager;
    private readonly ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;
    private readonly PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;
    private readonly PlaySaleEffectUseCase _playSaleEffectUseCase;

    public PlayEnhanceEffectUseCase(
        EnhanceManager enhanceManager, CurrencyManager currencyManager, SellManager sellManager,
        ShowCurrencyChangesUseCase showCurrencyChangesUseCase, PlayEquipmentEffectUseCase playEquipmentEffectUseCase,
        PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _enhanceManager = enhanceManager;
        _currencyManager = currencyManager;
        _sellManager = sellManager;
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _playSaleEffectUseCase = playSaleEffectUseCase;
    }

    // 망치를 내려친다.
    public event Action<EnhancePresentationPlan> StrikeRequested;

    // 최종 타격 화면의 시계를 공유한다. 포커스 이탈 중에는 공개도 함께 멈춘다.
    public Func<EnhancePresentationPlan, UniTask<bool>> WaitForFinalStrikeAsync { get; set; }

    // 결과, 보호, 콤보를 보여 준다. 다음 입력을 막지 않는다.
    public event Action<EnhancePresentationPlan> ResultRequested;

    // 10단위 특수 연출
    public event Func<EnhancePresentationPlan, UniTask> SpecialRequested;

    // 버프 획득·발동·종료와 장비 파괴. 획득과 파괴가 없으면 바로 끝난다.
    public event Func<EnhancePresentationPlan, UniTask> BuffRequested;

    public float SpecialSeconds => _enhanceManager.Config.SpecialEffectDuration;

    // 특수 연출과 타격까지. 끝나면 망치가 장비에 닿은 순간이다.
    public async UniTask StrikeAsync(EnhancePresentationPlan plan)
    {
        if (plan.HasSpecialBeforeStrike)
        {
            await PlaySpecialAsync(plan);
        }

        StrikeRequested?.Invoke(plan);
        if (plan.Result.IsFinal && WaitForFinalStrikeAsync != null)
        {
            // 화면이 닫혀도 같은 계정과 검의 확정 응답은 관리자가 반영한다.
            await WaitForFinalStrikeAsync(plan);
            return;
        }
        await UniTask.Delay(TimeSpan.FromSeconds(_enhanceManager.Config.HammerStrikeTime), DelayType.Realtime);
    }

    // 결과 공개부터. 각 Manager에 최신 상태를 반영한 뒤 부른다.
    public async UniTask RevealAsync(EnhancePresentationPlan plan)
    {
        ResultRequested?.Invoke(plan);
        ShowCurrencyChanges(plan.Result);
        if (!plan.Result.IsFinal && plan.Result.LevelAfter > plan.Result.LevelBefore)
        {
            if (plan.EquipmentEffect != EquipmentEffect.NewEquipment && plan.AutoSale == null)
            {
                _playEquipmentEffectUseCase.ShowGrowth(
                    plan.Result.EquipmentId, plan.Result.LevelAfter, plan.Result.Evolution.FirstReachedIndices);
            }
        }
        if (plan.HasSpecialOnReveal)
        {
            await PlaySpecialAsync(plan);
        }

        await PlayAsync(BuffRequested, plan);
        // 파괴 연출은 새 장비가 떨어지는 장면까지 보여 준다.
        if (!plan.Result.IsFinal && !plan.Result.IsDestroyed)
        {
            if (plan.EquipmentEffect != EquipmentEffect.None)
            {
                await _playEquipmentEffectUseCase.ExecuteAsync(plan.EquipmentEffect);
            }
        }

        if (plan.AutoSale != null)
        {
            await _playSaleEffectUseCase.ExecuteAsync(_sellManager.CreateSummary(plan.AutoSale));
        }
    }

    private UniTask PlaySpecialAsync(EnhancePresentationPlan plan)
    {
        return PlayAsync(SpecialRequested, plan);
    }

    private static async UniTask PlayAsync(Func<EnhancePresentationPlan, UniTask> requested, EnhancePresentationPlan plan)
    {
        if (requested != null)
        {
            Delegate[] handlers = requested.GetInvocationList();
            if (handlers.Length == 1)
            {
                await requested(plan);
                return;
            }

            var plays = new UniTask[handlers.Length];
            for (int i = 0; i < handlers.Length; i++)
            {
                plays[i] = ((Func<EnhancePresentationPlan, UniTask>)handlers[i])(plan);
            }
            await UniTask.WhenAll(plays);
        }
    }

    private void ShowCurrencyChanges(EnhanceResultDto result)
    {
        int count = (result.ActualCost > 0 ? 1 : 0) + (result.RefundGold > 0 ? 1 : 0);
        if (count == 0)
        {
            return;
        }
        var changes = new CurrencyChangeDto[count];
        if (result.ActualCost > 0)
        {
            changes[0] = CreateChange("enhancement_cost", -result.ActualCost);
        }
        if (result.RefundGold > 0)
        {
            changes[count - 1] = CreateChange("great_success_refund", result.RefundGold);
        }

        _showCurrencyChangesUseCase.Execute(changes);
    }

    private CurrencyChangeDto CreateChange(string reason, long amount)
    {
        long gold = _currencyManager.Balance.Gold;
        return new CurrencyChangeDto
        {
            Currency = "gold",
            Reason = reason,
            Requested = amount,
            Actual = amount,
            Previous = gold - amount,
            Current = gold
        };
    }
}
