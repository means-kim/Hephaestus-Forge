using System;
using System.Linq;
using Cysharp.Threading.Tasks;

// 판매 결과의 재화 알림, 금화 연출과 신규 장비 연출을 함께 재생한다. 자동 판매도 이것을 쓴다.
public class PlaySaleEffectUseCase
{
    private readonly SellManager _sellManager;
    private readonly ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;
    private readonly PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;

    public PlaySaleEffectUseCase(
        SellManager sellManager, ShowCurrencyChangesUseCase showCurrencyChangesUseCase,
        PlayEquipmentEffectUseCase playEquipmentEffectUseCase)
    {
        _sellManager = sellManager;
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
    }

    public event Func<SaleSummary, UniTask> Requested;

    public float Duration => _sellManager.Config.SaleDuration;

    public async UniTask ExecuteAsync(SaleSummary summary)
    {
        _showCurrencyChangesUseCase.Execute(summary.Changes);
        var plays = (Requested?.GetInvocationList() ?? Array.Empty<Delegate>())
            .Cast<Func<SaleSummary, UniTask>>().Select(play => play(summary)).ToList();
        if (summary.HasNewEquipment)
        {
            plays.Add(_playEquipmentEffectUseCase.ExecuteAsync(EquipmentEffect.NewEquipmentAfterSale));
        }

        await UniTask.WhenAll(plays);
    }
}
