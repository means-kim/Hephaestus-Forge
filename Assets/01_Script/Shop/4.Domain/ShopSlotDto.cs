using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class ShopSlotDto
{
    [Preserve]
    [JsonPropertyName("slot_index")]
    public int SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("is_purchased")]
    public bool IsPurchased { get; set; }

    [Preserve]
    [JsonPropertyName("is_locked")]
    public bool IsLocked { get; set; }

    [Preserve]
    [JsonPropertyName("is_new_slot")]
    public bool IsNewSlot { get; set; }
}
