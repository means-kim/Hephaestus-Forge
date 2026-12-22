using System;
using System.Linq;
using Cysharp.Threading.Tasks;

// 보관 장비 한 개를 판다. 취소했거나 지금 팔 수 없으면 null을 돌려준다.
public class SellStoredEquipmentUseCase
{
    private readonly SellManager _sellManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly PlaySaleEffectUseCase _playSaleEffectUseCase;

    public SellStoredEquipmentUseCase(
        SellManager sellManager, EquipmentManager equipmentManager, PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _sellManager = sellManager;
        _equipmentManager = equipmentManager;
        _playSaleEffectUseCase = playSaleEffectUseCase;
    }

    public UniTask<RpcResponseDto<SellResponseDto>> ExecuteAsync(Guid equipmentId, Func<SalePreview, UniTask<bool>> confirm)
    {
        EquipmentInstance equipment = _equipmentManager.Storage.First(item => item?.InstanceId == equipmentId);
        return _sellManager.SellAsync(equipment, confirm, _playSaleEffectUseCase.ExecuteAsync);
    }
}
