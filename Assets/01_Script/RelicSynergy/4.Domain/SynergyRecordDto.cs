using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyRecordDto
{
    [Preserve]
    [JsonPropertyName("category")]
    public string Category { get; set; }

    [Preserve]
    [JsonPropertyName("content_id")]
    public string ContentId { get; set; }

    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("is_new")]
    public bool IsNew { get; set; }
}
