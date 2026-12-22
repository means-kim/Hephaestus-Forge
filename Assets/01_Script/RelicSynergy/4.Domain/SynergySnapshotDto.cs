using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergySnapshotDto
{
    [Preserve]
    [JsonPropertyName("active_ids")]
    public string[] ActiveIds { get; set; }

    [Preserve]
    [JsonPropertyName("modifiers")]
    public SynergyEffectDto[] Modifiers { get; set; }

    [Preserve]
    [JsonPropertyName("pending")]
    public PendingEffectDto[] Pending { get; set; }
}
