using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyEffectDto
{
    [Preserve]
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_id")]
    public string SynergyId { get; set; }

    [Preserve]
    [JsonPropertyName("effect_type")]
    public string EffectType { get; set; }

    [Preserve]
    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [Preserve]
    [JsonPropertyName("max_value")]
    public decimal? MaxValue { get; set; }

    [Preserve]
    [JsonPropertyName("interval")]
    public int? Interval { get; set; }

    [Preserve]
    [JsonPropertyName("pending_effect_id")]
    public string PendingEffectId { get; set; }

    [Preserve]
    [JsonPropertyName("applies_to_final")]
    public bool AppliesToFinal { get; set; }

    [Preserve]
    [JsonPropertyName("is_negative")]
    public bool IsNegative { get; set; }
}
