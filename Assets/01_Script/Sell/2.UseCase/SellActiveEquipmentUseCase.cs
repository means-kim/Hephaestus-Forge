using System;
using Cysharp.Threading.Tasks;

// 활성 장비를 판다. 취소했거나 지금 팔 수 없으면 null을 돌려준다.
public class SellActiveEquipmentUseCase
{
    private readonly SellManager _sellManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly PlaySaleEffectUseCase _playSaleEffectUseCase;

    // Tab 직후에는 공용 입력 바인더가 아직 판매 버튼을 끄기 전일 수 있다.
    public Func<bool> IsStorageBlocked { private get; set; }

    public Guid? InputTarget => _sellManager.CanSell && IsStorageBlocked?.Invoke() != true
        ? _equipmentManager.Active?.InstanceId : null;

    public SellActiveEquipmentUseCase(
        SellManager sellManager, EquipmentManager equipmentManager, PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _sellManager = sellManager;
        _equipmentManager = equipmentManager;
        _playSaleEffectUseCase = playSaleEffectUseCase;
    }

    public UniTask<RpcResponseDto<SellResponseDto>> ExecuteAsync(Func<SalePreview, UniTask<bool>> confirm)
    {
        return _equipmentManager.Active == null || IsStorageBlocked?.Invoke() == true
            ? UniTask.FromResult<RpcResponseDto<SellResponseDto>>(null)
            : _sellManager.SellAsync(_equipmentManager.Active, confirm, _playSaleEffectUseCase.ExecuteAsync);
    }
}
