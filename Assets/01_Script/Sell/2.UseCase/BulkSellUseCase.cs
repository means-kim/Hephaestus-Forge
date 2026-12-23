using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;

// 보관함 화면에서 여러 장비를 골라 한 번에 판다.
public class BulkSellUseCase
{
    private readonly SellManager _sellManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly PlaySaleEffectUseCase _playSaleEffectUseCase;
    private readonly BulkSaleSelection _selection = new();

    public BulkSellUseCase(
        SellManager sellManager, EquipmentManager equipmentManager, PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        _sellManager = sellManager;
        _equipmentManager = equipmentManager;
        _playSaleEffectUseCase = playSaleEffectUseCase;
    }

    public IReadOnlyList<Guid> SelectedIds => _selection.Ids;

    // 고를 수 없으면 false다.
    public bool Toggle(Guid equipmentId)
    {
        EquipmentInstance equipment = _equipmentManager.Storage.FirstOrDefault(item => item?.InstanceId == equipmentId);
        return equipment != null && _selection.Toggle(equipment, _sellManager.Config);
    }

    // 고른 장비의 합계. 고른 장비가 없으면 null이다.
    public SalePreview GetPreview()
    {
        List<EquipmentInstance> equipments = GetSelected();
        return equipments.Count == 0 ? null : _sellManager.Preview(equipments);
    }

    public void Clear()
    {
        _selection.Clear();
    }

    // 취소했거나 지금 팔 수 없으면 null을 돌려준다. 팔리면 선택을 비운다.
    public async UniTask<RpcResponseDto<SellResponseDto>> ExecuteAsync(Func<SalePreview, UniTask<bool>> confirm)
    {
        var response = await _sellManager.SellBatchAsync(GetSelected(), confirm, _playSaleEffectUseCase.ExecuteAsync);
        if (response?.Success == true)
        {
            _selection.Clear();
        }

        return response;
    }

    private List<EquipmentInstance> GetSelected()
    {
        return _selection.Ids.Count == 0
            ? new List<EquipmentInstance>()
            : _selection.Resolve(_equipmentManager.Storage, _sellManager.Config);
    }
}
