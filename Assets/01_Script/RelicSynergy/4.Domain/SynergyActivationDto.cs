using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyActivationDto
{
    [Preserve]
    [JsonPropertyName("synergy_id")]
    public string SynergyId { get; set; }

    [Preserve]
    [JsonPropertyName("tier")]
    public string Tier { get; set; }
}
