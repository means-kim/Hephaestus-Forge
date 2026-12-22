using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버가 저장한 장비 한 개
[Preserve]
public class EquipmentInstanceDto
{
    [Preserve]
    [JsonPropertyName("instance_id")]
    public Guid InstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("equipment_id")]
    public string EquipmentId { get; set; }

    // 보관 중에만 있다.
    [Preserve]
    [JsonPropertyName("slot_index")]
    public int? SlotIndex { get; set; }

    // 보관 중에만 있다.
    [Preserve]
    [JsonPropertyName("stored_order")]
    public int? StoredOrder { get; set; }

    [Preserve]
    [JsonPropertyName("initial_level")]
    public int InitialLevel { get; set; }

    [Preserve]
    [JsonPropertyName("current_level")]
    public int CurrentLevel { get; set; }

    [Preserve]
    [JsonPropertyName("highest_level")]
    public int HighestLevel { get; set; }

    [Preserve]
    [JsonPropertyName("evolution_history")]
    public List<int> EvolutionHistory { get; set; }

    [Preserve]
    [JsonPropertyName("special_attempt_history")]
    public List<int> SpecialAttemptHistory { get; set; }

    [Preserve]
    [JsonPropertyName("protection_history")]
    public List<string> ProtectionHistory { get; set; }

    [Preserve]
    [JsonPropertyName("used_effects")]
    public List<string> UsedEffects { get; set; }

    [Preserve]
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Preserve]
    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }
}
