using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class PendingEffectDto
{
    [Preserve]
    [JsonPropertyName("effect_id")]
    public string EffectId { get; set; }

    [Preserve]
    [JsonPropertyName("source_synergy_id")]
    public string SourceSynergyId { get; set; }

    [Preserve]
    [JsonPropertyName("effect_type")]
    public string EffectType { get; set; }

    [Preserve]
    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [Preserve]
    [JsonPropertyName("remaining_uses")]
    public int RemainingUses { get; set; }

    [Preserve]
    [JsonPropertyName("owner_type")]
    public string OwnerType { get; set; }

    [Preserve]
    [JsonPropertyName("equipment_instance_id")]
    public string EquipmentInstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("granted_at")]
    public string GrantedAt { get; set; }

    [Preserve]
    [JsonPropertyName("acquired_order")]
    public long AcquiredOrder { get; set; }
}
