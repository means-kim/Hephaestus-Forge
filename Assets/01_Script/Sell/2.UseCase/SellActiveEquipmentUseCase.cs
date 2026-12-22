using System;
using Cysharp.Threading.Tasks;

// 활성 장비를 판다. 취소했거나 지금 팔 수 없으면 null을 돌려준다.
public class SellActiveEquipmentUseCase
{
    private readonly SellManager _sellManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly PlaySaleEffectUseCase _playSaleEffectUseCase;

    public SellActiveEquipmentUseCase(
        SellManager sellManager, EquipmentManager equipmentManager, PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _sellManager = sellManager;
        _equipmentManager = equipmentManager;
        _playSaleEffectUseCase = playSaleEffectUseCase;
    }

    public UniTask<RpcResponseDto<SellResponseDto>> ExecuteAsync(Func<SalePreview, UniTask<bool>> confirm)
    {
        return _equipmentManager.Active == null
            ? UniTask.FromResult<RpcResponseDto<SellResponseDto>>(null)
            : _sellManager.SellAsync(_equipmentManager.Active, confirm, _playSaleEffectUseCase.ExecuteAsync);
    }
}
