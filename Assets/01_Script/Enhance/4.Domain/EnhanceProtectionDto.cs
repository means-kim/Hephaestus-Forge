using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 하락이나 파괴를 막은 효과
[Preserve]
public class EnhanceProtectionDto
{
    [Preserve]
    [JsonPropertyName("source_id")]
    public string SourceId { get; set; }

    // full, replace_drop, drop_nullify
    [Preserve]
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("slot_index")]
    public int? SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("drop_level")]
    public int DropLevel { get; set; }
}
