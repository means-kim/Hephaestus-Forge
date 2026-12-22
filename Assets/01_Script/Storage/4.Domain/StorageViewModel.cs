using System;
using System.Collections.Generic;
using System.Linq;

// 선택과 드래그를 저장에 섞지 않고 장비 응답이 바뀔 때마다 다시 만든다.
public class StorageViewModel
{
    public StorageViewModel(StorageSlots slots, Func<EquipmentInstance, EquipmentDisplay> display,
        IEnumerable<BuffStateDto> effects, IEnumerable<string> saleEffects = null)
    {
        Slots = slots;
        Active = display(slots.Active);
        Items = Enumerable.Range(0, 5).Select(index => display(slots[index])).ToArray();
        LostEffects = LeavingEffects(effects, saleEffects).ToArray();
    }

    public StorageSlots Slots { get; }

    public EquipmentDisplay Active { get; }

    public IReadOnlyList<EquipmentDisplay> Items { get; }

    public IReadOnlyList<string> LostEffects { get; }

    public bool MatchesEffects(IEnumerable<BuffStateDto> effects, IEnumerable<string> saleEffects = null)
    {
        return new HashSet<string>(LostEffects).SetEquals(LeavingEffects(effects, saleEffects));
    }

    private IEnumerable<string> LeavingEffects(IEnumerable<BuffStateDto> effects, IEnumerable<string> saleEffects)
    {
        return effects.Where(effect => effect.EquipmentInstanceId.HasValue && effect.EquipmentInstanceId == Slots.Active?.InstanceId)
            .Select(effect => effect.SourceId).Where(id => id == "B04" || id == "B07")
            .Union(saleEffects ?? Array.Empty<string>());
    }
}
