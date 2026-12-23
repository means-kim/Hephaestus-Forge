using System;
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
        Delegate[] handlers = Requested?.GetInvocationList() ?? Array.Empty<Delegate>();
        int count = handlers.Length + (summary.HasNewEquipment ? 1 : 0);
        if (count == 0)
        {
            return;
        }

        var plays = new UniTask[count];
        for (int i = 0; i < handlers.Length; i++)
        {
            plays[i] = ((Func<SaleSummary, UniTask>)handlers[i])(summary);
        }
        if (summary.HasNewEquipment)
        {
            plays[handlers.Length] = _playEquipmentEffectUseCase.ExecuteAsync(EquipmentEffect.NewEquipmentAfterSale);
        }
        await UniTask.WhenAll(plays);
    }
}
