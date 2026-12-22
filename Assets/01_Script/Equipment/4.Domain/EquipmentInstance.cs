using System;
using System.Collections.Generic;

// 장비 개체 하나. 값이 바뀌면 서버 응답으로 새로 만든다.
public class EquipmentInstance
{
    public EquipmentInstance(EquipmentInstanceDto dto)
    {
        InstanceId = dto.InstanceId;
        SlotIndex = dto.SlotIndex;
        StoredOrder = dto.StoredOrder;
        InitialLevel = dto.InitialLevel;
        CurrentLevel = dto.CurrentLevel;
        HighestLevel = dto.HighestLevel;
        EvolutionHistory = dto.EvolutionHistory;
        SpecialAttemptHistory = dto.SpecialAttemptHistory;
        ProtectionHistory = dto.ProtectionHistory;
        UsedEffects = dto.UsedEffects;
    }

    public Guid InstanceId { get; }

    public EquipmentLocation Location => SlotIndex.HasValue ? EquipmentLocation.Storage : EquipmentLocation.Active;

    public int? SlotIndex { get; }

    public int? StoredOrder { get; }

    public int InitialLevel { get; }

    public int CurrentLevel { get; }

    public int HighestLevel { get; }

    public IReadOnlyList<int> EvolutionHistory { get; }

    public IReadOnlyList<int> SpecialAttemptHistory { get; }

    public IReadOnlyList<string> ProtectionHistory { get; }

    public IReadOnlyList<string> UsedEffects { get; }
}
