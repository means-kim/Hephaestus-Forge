using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyChangeDto
{
    [Preserve]
    [JsonPropertyName("discovered")]
    public string[] Discovered { get; set; }

    [Preserve]
    [JsonPropertyName("activated")]
    public SynergyActivationDto[] Activated { get; set; }

    [Preserve]
    [JsonPropertyName("deactivated")]
    public string[] Deactivated { get; set; }

    [Preserve]
    [JsonPropertyName("is_dual")]
    public bool IsDual { get; set; }
}
