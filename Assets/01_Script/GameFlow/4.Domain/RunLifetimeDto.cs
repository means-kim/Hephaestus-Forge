using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RunLifetimeDto
{
    [Preserve]
    [JsonPropertyName("total_runs")]
    public long TotalRuns { get; set; }

    [Preserve]
    [JsonPropertyName("total_play_ms")]
    public long TotalPlayMs { get; set; }

    [Preserve]
    [JsonPropertyName("total_attempts")]
    public long TotalAttempts { get; set; }

    [Preserve]
    [JsonPropertyName("total_destructions")]
    public long TotalDestructions { get; set; }

    [Preserve]
    [JsonPropertyName("total_game_overs")]
    public int TotalGameOvers { get; set; }

    [Preserve]
    [JsonPropertyName("total_abandons")]
    public int TotalAbandons { get; set; }

    [Preserve]
    [JsonPropertyName("total_clears")]
    public int TotalClears { get; set; }

    [Preserve]
    [JsonPropertyName("highest_level")]
    public int HighestLevel { get; set; }

    [Preserve]
    [JsonPropertyName("highest_sale_price")]
    public long HighestSalePrice { get; set; }

    [Preserve]
    [JsonPropertyName("max_combo")]
    public int MaxCombo { get; set; }

    [Preserve]
    [JsonPropertyName("fastest_clear_ms")]
    public long? FastestClearMs { get; set; }
}
