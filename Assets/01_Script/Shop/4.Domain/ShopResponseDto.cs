using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class ShopResponseDto
{
    [JsonIgnore]
    public int[] RefreshOrder { get; set; } = System.Array.Empty<int>();

    [JsonIgnore]
    public bool FreeRefresh { get; set; }

    [Preserve]
    [JsonPropertyName("refreshed_slots")]
    public ShopSlotDto[] RefreshedSlots { get; set; }

    [Preserve]
    [JsonPropertyName("new_legendary_count")]
    public int NewLegendaryCount { get; set; }

    [Preserve]
    [JsonPropertyName("is_triple_legendary")]
    public bool IsTripleLegendary { get; set; }

    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("price")]
    public int Price { get; set; }

    [Preserve]
    [JsonPropertyName("refund")]
    public int Refund { get; set; }

    [Preserve]
    [JsonPropertyName("replaced_relic_id")]
    public string ReplacedRelicId { get; set; }

    [Preserve]
    [JsonPropertyName("relic_slot")]
    public int RelicSlot { get; set; }

    [Preserve]
    [JsonPropertyName("ether_delta")]
    public int EtherDelta { get; set; }

    [Preserve]
    [JsonPropertyName("ether_overflow")]
    public int EtherOverflow { get; set; }

    [Preserve]
    [JsonPropertyName("synergy")]
    public SynergyChangeDto Synergy { get; set; }

    [Preserve]
    [JsonPropertyName("codex_events")]
    public System.Text.Json.JsonElement CodexEvents { get; set; }
}
