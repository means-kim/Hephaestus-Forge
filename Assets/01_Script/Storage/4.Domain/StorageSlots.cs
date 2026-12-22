using System;
using System.Collections.Generic;
using System.Linq;

public class StorageSlots
{
    private readonly IReadOnlyList<EquipmentInstance> _items;

    public StorageSlots(EquipmentInstance active, IReadOnlyList<EquipmentInstance> items, int count)
    {
        if (count != 5 || items.Count != count)
        {
            throw new ArgumentException("보관함은 빈칸을 포함해 5칸이어야 합니다.");
        }

        Active = active;
        _items = items;
        var ids = new HashSet<Guid>();
        var orders = new HashSet<int>();
        if (active != null)
        {
            if (active.SlotIndex.HasValue || active.StoredOrder.HasValue)
            {
                throw new ArgumentException("활성 장비에 보관 위치가 남아 있습니다.");
            }

            if (active.InstanceId == Guid.Empty)
            {
                throw new ArgumentException("활성 장비 ID가 없습니다.");
            }

            ids.Add(active.InstanceId);
        }

        for (int i = 0; i < count; i++)
        {
            EquipmentInstance item = items[i];
            if (item == null)
            {
                FirstEmpty ??= i;
                EmptyCount++;
                continue;
            }

            if (item.InstanceId == Guid.Empty || !ids.Add(item.InstanceId))
            {
                throw new ArgumentException("보관 장비 ID가 없거나 중복되었습니다.");
            }

            if (item.SlotIndex != i)
            {
                throw new ArgumentException("장비 위치가 잘못되었습니다.");
            }

            if (!(item.StoredOrder >= 0) || !orders.Add(item.StoredOrder.Value))
            {
                throw new ArgumentException("보관 순서가 잘못되었습니다.");
            }
        }
    }

    public EquipmentInstance Active { get; }

    public int EmptyCount { get; }

    public int? FirstEmpty { get; }

    public bool CanStore => Active != null && IsEligible(Active);

    public IEnumerable<Guid> BulkCandidates => _items.Where(item => item != null && item.CurrentLevel < 99)
        .Select(item => item.InstanceId);

    public EquipmentInstance this[int index] => _items[index];

    public bool Contains(int index) => index >= 0 && index < _items.Count;

    private static bool IsEligible(EquipmentInstance item)
    {
        return SaleKindJudge.IsNormal(item) && EquipmentActionPolicy.CanSellOrStore(item);
    }
}
