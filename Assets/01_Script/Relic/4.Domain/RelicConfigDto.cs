using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicConfigDto
{
    [Preserve]
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [Preserve]
    [JsonPropertyName("slot_count")]
    public int SlotCount { get; set; }

    [Preserve]
    [JsonPropertyName("refund_rate")]
    public decimal RefundRate { get; set; }

    [Preserve]
    [JsonPropertyName("max_amplify_multiplier")]
    public decimal MaxAmplifyMultiplier { get; set; }

    [Preserve]
    [JsonPropertyName("protect_duration")]
    public decimal ProtectDuration { get; set; }
}
