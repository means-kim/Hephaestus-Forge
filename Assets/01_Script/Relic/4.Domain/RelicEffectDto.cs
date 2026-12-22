using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicEffectDto
{
    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("effect_index")]
    public int EffectIndex { get; set; }

    [Preserve]
    [JsonPropertyName("effect_type")]
    public string EffectType { get; set; }

    [Preserve]
    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [Preserve]
    [JsonPropertyName("cap")]
    public decimal? Cap { get; set; }

    [Preserve]
    [JsonPropertyName("interval")]
    public int? Interval { get; set; }

    [Preserve]
    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [Preserve]
    [JsonPropertyName("initial")]
    public int? Initial { get; set; }

    [Preserve]
    [JsonPropertyName("threshold")]
    public int? Threshold { get; set; }

    [Preserve]
    [JsonPropertyName("is_amplifiable")]
    public bool IsAmplifiable { get; set; }

    [Preserve]
    [JsonPropertyName("is_negative")]
    public bool IsNegative { get; set; }

    [Preserve]
    [JsonPropertyName("applies_final")]
    public bool AppliesFinal { get; set; }
}
