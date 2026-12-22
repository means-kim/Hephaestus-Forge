using System;
using System.Collections.Generic;
using System.Linq;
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
    public event Action StrikeRequested;

    // 결과, 보호, 콤보를 보여 준다. 다음 입력을 막지 않는다.
    public event Action<EnhancePresentationPlan> ResultRequested;

    // 10단위 특수 연출
    public event Func<EnhancePresentationPlan, UniTask> SpecialRequested;

    public float SpecialSeconds => _enhanceManager.Config.SpecialEffectDuration;

    // 특수 연출과 타격까지. 끝나면 망치가 장비에 닿은 순간이다.
    public async UniTask StrikeAsync(EnhancePresentationPlan plan)
    {
        if (plan.HasSpecialBeforeStrike)
        {
            await PlaySpecialAsync(plan);
        }

        StrikeRequested?.Invoke();
        await UniTask.Delay(TimeSpan.FromSeconds(_enhanceManager.Config.HammerStrikeTime), DelayType.Realtime);
    }

    // 결과 공개부터. 각 Manager에 최신 상태를 반영한 뒤 부른다.
    public async UniTask RevealAsync(EnhancePresentationPlan plan)
    {
        ResultRequested?.Invoke(plan);
        ShowCurrencyChanges(plan.Result);
        if (plan.HasSpecialOnReveal)
        {
            await PlaySpecialAsync(plan);
        }

        if (plan.EquipmentEffect != EquipmentEffect.None)
        {
            await _playEquipmentEffectUseCase.ExecuteAsync(plan.EquipmentEffect);
        }

        if (plan.AutoSale != null)
        {
            await _playSaleEffectUseCase.ExecuteAsync(_sellManager.CreateSummary(plan.AutoSale));
        }
    }

    private async UniTask PlaySpecialAsync(EnhancePresentationPlan plan)
    {
        if (SpecialRequested != null)
        {
            await UniTask.WhenAll(SpecialRequested.GetInvocationList()
                .Cast<Func<EnhancePresentationPlan, UniTask>>().Select(play => play(plan)));
        }
    }

    private void ShowCurrencyChanges(EnhanceResultDto result)
    {
        var changes = new List<CurrencyChangeDto>();
        if (result.ActualCost > 0)
        {
            changes.Add(CreateChange("enhancement_cost", -result.ActualCost));
        }

        if (result.RefundGold > 0)
        {
            changes.Add(CreateChange("great_success_refund", result.RefundGold));
        }

        _showCurrencyChangesUseCase.Execute(changes.ToArray());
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
