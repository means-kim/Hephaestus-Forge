using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class ShopConfigDto
{
    [Preserve]
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [Preserve]
    [JsonPropertyName("slot_count")]
    public int SlotCount { get; set; }

    [Preserve]
    [JsonPropertyName("max_locked_count")]
    public int MaxLockedCount { get; set; }

    [Preserve]
    [JsonPropertyName("refresh_cost")]
    public int RefreshCost { get; set; }

    [Preserve]
    [JsonPropertyName("guarantee_common_at_start")]
    public bool GuaranteeCommonAtStart { get; set; }

    [Preserve]
    [JsonPropertyName("guarantee_common_on_first_ether")]
    public bool GuaranteeCommonOnFirstEther { get; set; }

    [Preserve]
    [JsonPropertyName("max_reroll_attempts")]
    public int MaxRerollAttempts { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }

    [Preserve]
    [JsonPropertyName("refresh_duration")]
    public float RefreshDuration { get; set; }

    [Preserve]
    [JsonPropertyName("legendary_refresh_duration")]
    public float LegendaryRefreshDuration { get; set; }

    [Preserve]
    [JsonPropertyName("triple_legendary_duration")]
    public float TripleLegendaryDuration { get; set; }
}
