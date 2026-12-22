using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RelicDto
{
    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [Preserve]
    [JsonPropertyName("grade")]
    public string Grade { get; set; }

    [Preserve]
    [JsonPropertyName("price")]
    public int Price { get; set; }

    [Preserve]
    [JsonPropertyName("category")]
    public string Category { get; set; }

    [Preserve]
    [JsonPropertyName("lore")]
    public string Lore { get; set; }

    [Preserve]
    [JsonPropertyName("effect_text")]
    public string EffectText { get; set; }

    [Preserve]
    [JsonPropertyName("asset_key")]
    public string AssetKey { get; set; }

    [Preserve]
    [JsonPropertyName("sort_order")]
    public int SortOrder { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
