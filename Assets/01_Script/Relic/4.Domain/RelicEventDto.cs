using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicEventDto
{
    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("slot_index")]
    public int SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [Preserve]
    [JsonPropertyName("reason")]
    public string Reason { get; set; }
}
