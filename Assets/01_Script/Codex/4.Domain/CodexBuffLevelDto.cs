using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexBuffLevelDto
{
    [Preserve]
    [JsonPropertyName("buff_id")]
    public string BuffId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("effect_value")]
    public decimal? EffectValue { get; set; }

    [Preserve]
    [JsonPropertyName("uses")]
    public int? Uses { get; set; }

    [Preserve]
    [JsonPropertyName("duration_ms")]
    public int? DurationMs { get; set; }
}
