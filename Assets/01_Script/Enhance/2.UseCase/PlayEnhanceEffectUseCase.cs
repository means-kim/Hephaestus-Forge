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
    private int _cancelCount;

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
        if (_enhanceManager != null)
        {
            _enhanceManager.Cancelled += Cancel;
        }
    }

    // 재생 중인 타격과 결과 연출을 바로 지운다.
    public event Action Cancelled;

    // 망치를 내려친다.
    public event Action<EnhancePresentationPlan> StrikeRequested;

    // 최종 타격 화면의 시계를 공유한다. 포커스 이탈 중에는 공개도 함께 멈춘다.
    public Func<EnhancePresentationPlan, UniTask<bool>> WaitForFinalStrikeAsync { get; set; }

    // 결과, 보호, 콤보를 보여 준다. 다음 입력을 막지 않는다.
    public event Action<EnhancePresentationPlan> ResultRequested;

    // 10단위 특수 연출. 화면에 표시할 단계를 넘긴다.
    public event Func<int, UniTask> SpecialRequested;

    // 버프 획득·발동·종료와 장비 파괴. 획득과 파괴가 없으면 바로 끝난다.
    public event Func<EnhancePresentationPlan, UniTask> BuffRequested;

    public float SpecialSeconds => _enhanceManager.Config.SpecialEffectDuration;

    // 특수 연출과 타격까지. 끝나면 망치가 장비에 닿은 순간이다.
    public async UniTask StrikeAsync(EnhancePresentationPlan plan)
    {
        if (plan.HasSpecialBeforeStrike)
        {
            int cancelCount = _cancelCount;
            await PlayAsync(SpecialRequested, plan.AttemptBoundary);
            // 특수 연출 중 회차가 바뀌었으면 이전 망치질을 새 회차에서 시작하지 않는다.
            if (cancelCount != _cancelCount)
            {
                return;
            }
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
        int cancelCount = _cancelCount;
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
            await PlayAsync(SpecialRequested, plan.ReachedBoundary);
            if (cancelCount != _cancelCount)
            {
                return;
            }
        }

        await PlayAsync(BuffRequested, plan);
        if (cancelCount != _cancelCount)
        {
            return;
        }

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

    private void Cancel()
    {
        _cancelCount++;
        Cancelled?.Invoke();
    }

    private static async UniTask PlayAsync<T>(Func<T, UniTask> requested, T value)
    {
        if (requested != null)
        {
            Delegate[] handlers = requested.GetInvocationList();
            if (handlers.Length == 1)
            {
                await requested(value);
                return;
            }

            var plays = new UniTask[handlers.Length];
            for (int i = 0; i < handlers.Length; i++)
            {
                plays[i] = ((Func<T, UniTask>)handlers[i])(value);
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
