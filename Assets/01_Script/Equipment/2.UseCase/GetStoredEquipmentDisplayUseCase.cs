using System.Collections.Generic;
using System.Linq;

// 보관함 슬롯 순서대로 표시 값을 돌려준다. 빈 칸은 null이다.
public class GetStoredEquipmentDisplayUseCase
{
    private readonly EquipmentManager _equipmentManager;

    public GetStoredEquipmentDisplayUseCase(EquipmentManager equipmentManager)
    {
        _equipmentManager = equipmentManager;
    }

    public IReadOnlyList<EquipmentDisplay> Execute()
    {
        return _equipmentManager.Storage.Select(_equipmentManager.GetDisplay).ToList();
    }
}
