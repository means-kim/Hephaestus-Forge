using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class SynergyDto
{
    [Preserve]
    [JsonPropertyName("synergy_id")]
    public string SynergyId { get; set; }

    [Preserve]
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [Preserve]
    [JsonPropertyName("name_en")]
    public string NameEn { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_type")]
    public string SynergyType { get; set; }

    [Preserve]
    [JsonPropertyName("required_relic_ids")]
    public string[] RequiredRelicIds { get; set; }

    [Preserve]
    [JsonPropertyName("min_cost")]
    public int MinCost { get; set; }

    [Preserve]
    [JsonPropertyName("effect_text")]
    public string EffectText { get; set; }

    [Preserve]
    [JsonPropertyName("description")]
    public string Description { get; set; }

    [Preserve]
    [JsonPropertyName("discovery_hint")]
    public string DiscoveryHint { get; set; }

    [Preserve]
    [JsonPropertyName("theme_color")]
    public string ThemeColor { get; set; }

    [Preserve]
    [JsonPropertyName("asset_key")]
    public string AssetKey { get; set; }

    [Preserve]
    [JsonPropertyName("sort_order")]
    public int SortOrder { get; set; }
}
