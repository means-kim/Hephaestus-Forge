using System;

// 활성 장비의 판매가와 판매 진행 여부를 화면에 넘긴다.
public class GetSalePreviewUseCase
{
    private readonly SellManager _sellManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly CurrencyManager _currencyManager;

    public GetSalePreviewUseCase(
        SellManager sellManager, EquipmentManager equipmentManager, CurrencyManager currencyManager)
    {
        _sellManager = sellManager;
        _equipmentManager = equipmentManager;
        _currencyManager = currencyManager;
        _equipmentManager.Changed += Notify;
        // 이동 응답의 강화 비용 알림은 새 유물 배치가 적용되기 전에 온다.
        _sellManager.RelicMoved += Notify;
        _currencyManager.Changed += Notify;
        _sellManager.StateChanged += _ => Notify();
    }

    public event Action Changed;

    // 확인, 요청이나 연출이 진행 중이다.
    public bool IsSelling => _sellManager.State != SaleState.Idle;

    // 골드가 부족하거나 곧 부족하면 판매 버튼을 강조한다.
    public bool IsGoldShort => _currencyManager.Balance != null
        && _currencyManager.GoldState is GoldState.Warning or GoldState.Insufficient;

    // 활성 장비가 없으면 null이다.
    public SalePreview Execute()
    {
        return _equipmentManager.Active == null ? null : _sellManager.Preview(new[] { _equipmentManager.Active });
    }

    private void Notify()
    {
        Changed?.Invoke();
    }
}
