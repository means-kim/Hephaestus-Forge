using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class ShopProbabilityDto
{
    [Preserve]
    [JsonPropertyName("min_level")]
    public int MinLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_level")]
    public int MaxLevel { get; set; }

    [Preserve]
    [JsonPropertyName("common_weight")]
    public decimal CommonWeight { get; set; }

    [Preserve]
    [JsonPropertyName("rare_weight")]
    public decimal RareWeight { get; set; }

    [Preserve]
    [JsonPropertyName("legendary_weight")]
    public decimal LegendaryWeight { get; set; }
}
