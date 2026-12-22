using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexEventDto
{
    [Preserve]
    [JsonPropertyName("registered_ids")]
    public string[] RegisteredIds { get; set; }

    [Preserve]
    [JsonPropertyName("completed_categories")]
    public string[] CompletedCategories { get; set; }

    [Preserve]
    [JsonPropertyName("is_complete")]
    public bool IsComplete { get; set; }
}
