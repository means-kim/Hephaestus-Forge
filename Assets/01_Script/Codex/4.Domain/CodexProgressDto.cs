using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexProgressDto
{
    [Preserve]
    [JsonPropertyName("seen")]
    public string[] Seen { get; set; }

    [Preserve]
    [JsonPropertyName("last_category")]
    public string LastCategory { get; set; }

    [Preserve]
    [JsonPropertyName("cover_seen")]
    public bool CoverSeen { get; set; }
}
