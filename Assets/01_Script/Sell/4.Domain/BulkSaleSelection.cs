using System;
using System.Collections.Generic;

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
}
