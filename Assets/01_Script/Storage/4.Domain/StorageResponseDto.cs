using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class StorageResponseDto
{
    [Preserve]
    [JsonPropertyName("action")]
    public string Action { get; set; }

    [Preserve]
    [JsonPropertyName("stored_equipment_id")]
    public System.Guid StoredEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("slot_index")]
    public int SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("new_equipment_id")]
    public System.Guid? NewEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("is_combo_reset")]
    public bool IsComboReset { get; set; }

    [Preserve]
    [JsonPropertyName("sale")]
    public SellResponseDto Sale { get; set; }

    [Preserve]
    [JsonPropertyName("buff_events")]
    public System.Text.Json.JsonElement BuffEvents { get; set; }
}
