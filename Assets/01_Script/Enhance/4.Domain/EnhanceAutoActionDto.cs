using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 목표를 지났거나 99강에 닿았을 때 서버가 한 일
[Preserve]
public class EnhanceAutoActionDto
{
    // stored, sold, paused
    [Preserve]
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [Preserve]
    [JsonPropertyName("stored_equipment_id")]
    public Guid? StoredEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("slot_index")]
    public int? SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("new_equipment_id")]
    public Guid? NewEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("sale")]
    public SellResponseDto Sale { get; set; }
}
