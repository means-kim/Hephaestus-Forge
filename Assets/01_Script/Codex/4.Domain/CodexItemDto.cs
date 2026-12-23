using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexItemDto
{
    [Preserve]
    [JsonPropertyName("category")]
    public string Category { get; set; }

    [Preserve]
    [JsonPropertyName("content_id")]
    public string ContentId { get; set; }

    [Preserve]
    [JsonPropertyName("display_id")]
    public string DisplayId { get; set; }

    [Preserve]
    [JsonPropertyName("sort_order")]
    public int SortOrder { get; set; }

    [Preserve]
    [JsonPropertyName("required_level")]
    public int? RequiredLevel { get; set; }

    [Preserve]
    [JsonPropertyName("start_gold")]
    public int StartGold { get; set; }

    [Preserve]
    [JsonPropertyName("rare_weight")]
    public int RareWeight { get; set; }

    [Preserve]
    [JsonPropertyName("legendary_weight")]
    public int LegendaryWeight { get; set; }

    [Preserve]
    [JsonPropertyName("hint")]
    public string Hint { get; set; }

    [Preserve]
    [JsonPropertyName("description")]
    public string Description { get; set; }

    [Preserve]
    [JsonPropertyName("quote")]
    public string Quote { get; set; }
}
