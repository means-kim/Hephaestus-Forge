using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 서버가 확정한 활성·보관 장비를 보관하고 회차의 장비 규칙으로 표시 값을 만든다.
public class EquipmentManager
{
    private const string StateKey = "active_equipment";

    private readonly MasterDataManager _masterDataManager;

    public EquipmentManager(MasterDataManager masterDataManager)
    {
        _masterDataManager = masterDataManager;
    }

    // 장비 상태를 받을 때마다 알린다.
    public event Action Changed;

    // 회차에 들어가기 전에는 null이다.
    public EquipmentInstance Active { get; private set; }

    // 슬롯 0~4 순서이고 빈 칸은 null이다.
    public IReadOnlyList<EquipmentInstance> Storage { get; private set; } = Array.Empty<EquipmentInstance>();

    public EquipmentConfigDto Config =>
        _masterDataManager.Rules.Get<EquipmentConfigDto>(EquipmentConfigDto.SystemType, EquipmentConfigDto.ContentId);

    // 각 기능은 응답의 state_changes를 그대로 넘긴다. 장비가 바뀌지 않은 응답이면 무시한다.
    public void ApplyStateChanges(JsonElement stateChanges)
    {
        if (stateChanges.TryGetProperty(StateKey, out _))
        {
            ApplySnapshot(stateChanges.Deserialize<EquipmentSnapshotDto>());
        }
    }

    public void ApplySnapshot(EquipmentSnapshotDto snapshot)
    {
        Active = Create(snapshot.ActiveEquipment);
        Storage = snapshot.Storage.Select(Create).ToList();
        Changed?.Invoke();
    }

    public EquipmentDisplay GetDisplay(EquipmentInstance equipment)
    {
        return equipment == null
            ? null
            : new EquipmentDisplay(equipment, CreateResolver(), new EquipmentGlowCalculator(Config));
    }

    public EquipmentEvolutionDiff Compare(int fromLevel, int toLevel)
    {
        return new EquipmentEvolutionDiff(CreateResolver(), fromLevel, toLevel);
    }

    public EquipmentAppearanceResolver CreateResolver()
    {
        return new EquipmentAppearanceResolver(
            ReadAll<EquipmentDefinitionDto>(EquipmentDefinitionDto.ContentId),
            ReadAll<EquipmentGradeDto>(EquipmentGradeDto.ContentId),
            Config.AppearanceInterval);
    }

    private static EquipmentInstance Create(EquipmentInstanceDto dto)
    {
        return dto == null ? null : new EquipmentInstance(dto);
    }

    private List<T> ReadAll<T>(string contentId)
    {
        return _masterDataManager.Rules.GetAll(EquipmentConfigDto.SystemType, contentId)
            .Select(BalanceRuleSet.Read<T>).ToList();
    }
}
