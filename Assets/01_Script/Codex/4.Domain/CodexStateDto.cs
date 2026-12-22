using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexStateDto
{
    [Preserve]
    [JsonPropertyName("growth")]
    public CodexGrowthDto Growth { get; set; }

    [Preserve]
    [JsonPropertyName("entries")]
    public CodexEntryDto[] Entries { get; set; }

    [Preserve]
    [JsonPropertyName("last_category")]
    public string LastCategory { get; set; }

    [Preserve]
    [JsonPropertyName("cover_seen")]
    public bool CoverSeen { get; set; }
}
