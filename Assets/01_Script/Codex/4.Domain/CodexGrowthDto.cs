using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexGrowthDto
{
    [Preserve]
    [JsonPropertyName("registered")]
    public int Registered { get; set; }

    [Preserve]
    [JsonPropertyName("target")]
    public int Target { get; set; }

    [Preserve]
    [JsonPropertyName("counts")]
    public System.Collections.Generic.Dictionary<string, int> Counts { get; set; }

    [Preserve]
    [JsonPropertyName("completed_categories")]
    public string[] CompletedCategories { get; set; }

    [Preserve]
    [JsonPropertyName("is_complete")]
    public bool IsComplete { get; set; }

    [Preserve]
    [JsonPropertyName("gold_bonus")]
    public int GoldBonus { get; set; }

    [Preserve]
    [JsonPropertyName("ether_bonus")]
    public int EtherBonus { get; set; }

    [Preserve]
    [JsonPropertyName("free_refresh_max")]
    public int FreeRefreshMax { get; set; }

    [Preserve]
    [JsonPropertyName("rare_bonus")]
    public decimal RareBonus { get; set; }

    [Preserve]
    [JsonPropertyName("legendary_bonus")]
    public decimal LegendaryBonus { get; set; }

    [Preserve]
    [JsonPropertyName("buff_bonus")]
    public decimal BuffBonus { get; set; }
}
