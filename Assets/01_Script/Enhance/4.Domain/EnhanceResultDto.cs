using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화 한 번의 결과
[Preserve]
public class EnhanceResultDto
{
    [Preserve]
    [JsonPropertyName("equipment_id")]
    public Guid EquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("attempt_id")]
    public Guid? AttemptId { get; set; }

    [Preserve]
    [JsonPropertyName("is_final")]
    public bool IsFinal { get; set; }

    [Preserve]
    [JsonPropertyName("is_cleared")]
    public bool IsCleared { get; set; }

    // great_success, success, failure, slip, great_failure, destroy
    [Preserve]
    [JsonPropertyName("initial_result")]
    public string InitialResult { get; set; }

    // initial_result와 같거나 protected, replaced_drop
    [Preserve]
    [JsonPropertyName("final_result")]
    public string FinalResult { get; set; }

    [Preserve]
    [JsonPropertyName("level_before")]
    public int LevelBefore { get; set; }

    // 실제로 파괴되면 파괴 직전 단계다.
    [Preserve]
    [JsonPropertyName("level_after")]
    public int LevelAfter { get; set; }

    [Preserve]
    [JsonPropertyName("rolled_delta")]
    public int? RolledDelta { get; set; }

    [Preserve]
    [JsonPropertyName("applied_delta")]
    public int AppliedDelta { get; set; }

    [Preserve]
    [JsonPropertyName("actual_cost")]
    public long ActualCost { get; set; }

    [Preserve]
    [JsonPropertyName("refund_gold")]
    public long RefundGold { get; set; }

    [Preserve]
    [JsonPropertyName("is_free")]
    public bool IsFree { get; set; }

    [Preserve]
    [JsonPropertyName("free_source")]
    public string FreeSource { get; set; }

    // 계정의 첫 강화(T01) 보정. 확률 검증에서 제외한다.
    [Preserve]
    [JsonPropertyName("is_tutorial_adjusted")]
    public bool IsTutorialAdjusted { get; set; }

    [Preserve]
    [JsonPropertyName("previous_combo")]
    public int PreviousCombo { get; set; }

    [Preserve]
    [JsonPropertyName("new_combo")]
    public int NewCombo { get; set; }

    [Preserve]
    [JsonPropertyName("protection")]
    public EnhanceProtectionDto Protection { get; set; }

    [Preserve]
    [JsonPropertyName("is_destroyed")]
    public bool IsDestroyed { get; set; }

    [Preserve]
    [JsonPropertyName("new_equipment_id")]
    public Guid? NewEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("inherited_level")]
    public int? InheritedLevel { get; set; }

    [Preserve]
    [JsonPropertyName("evolution")]
    public EnhanceEvolutionDto Evolution { get; set; }

    [Preserve]
    [JsonPropertyName("special")]
    public EnhanceSpecialDto Special { get; set; }

    [Preserve]
    [JsonPropertyName("auto_action")]
    public EnhanceAutoActionDto AutoAction { get; set; }

    [Preserve]
    [JsonPropertyName("relic_changes")]
    public RelicActionDto RelicChanges { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_changes")]
    public EnhanceSynergyDto SynergyChanges { get; set; }

    [Preserve]
    [JsonPropertyName("buff_events")]
    public BuffEventDto[] BuffEvents { get; set; }

    [Preserve]
    [JsonPropertyName("codex_events")]
    public CodexEventDto[] CodexEvents { get; set; }
}
