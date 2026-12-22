using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyConfigDto
{
    [Preserve]
    [JsonPropertyName("first_completion_duration")]
    public decimal FirstCompletionDuration { get; set; }

    [Preserve]
    [JsonPropertyName("completed_before_duration")]
    public decimal CompletedBeforeDuration { get; set; }

    [Preserve]
    [JsonPropertyName("reactivation_duration")]
    public decimal ReactivationDuration { get; set; }
}
