using System;
using System.Collections.Generic;
using System.Linq;

// 일괄 판매할 보관 장비를 고른다.
public class BulkSaleSelection
{
    private readonly List<Guid> _ids = new();

    public IReadOnlyList<Guid> Ids => _ids;

    public static bool CanSelect(EquipmentInstance equipment, SellConfigDto config)
    {
        return equipment?.Location == EquipmentLocation.Storage && equipment.CurrentLevel < config.SpecialConfirmLevel;
    }

    // 99강 이상이거나 최대 개수를 넘으면 고르지 않고 false를 돌려준다.
    public bool Toggle(EquipmentInstance equipment, SellConfigDto config)
    {
        if (_ids.Remove(equipment.InstanceId))
        {
            return true;
        }

        if (!CanSelect(equipment, config) || _ids.Count >= config.MaxBulkSaleCount)
        {
            return false;
        }

        _ids.Add(equipment.InstanceId);
        return true;
    }

    public void Clear()
    {
        _ids.Clear();
    }

    // 슬롯 정렬이 바뀌어도 확인창과 판매 연출은 사용자가 선택한 순서를 따른다.
    public List<EquipmentInstance> Resolve(IReadOnlyList<EquipmentInstance> storage, SellConfigDto config)
    {
        var items = new List<EquipmentInstance>(_ids.Count);
        foreach (Guid id in _ids)
        {
            var item = storage.FirstOrDefault(candidate => candidate?.InstanceId == id);
            if (!CanSelect(item, config))
            {
                // 누락되거나 +99가 된 장비가 있으면 부분 판매하지 않는다.
                items.Clear();
                break;
            }
            items.Add(item);
        }
        return items;
    }
}
