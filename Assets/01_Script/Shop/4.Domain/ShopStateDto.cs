using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class ShopStateDto
{
    [Preserve]
    [JsonPropertyName("shop_version")]
    public long ShopVersion { get; set; }

    [Preserve]
    [JsonPropertyName("slots")]
    public ShopSlotDto[] Slots { get; set; }

    [Preserve]
    [JsonPropertyName("has_new")]
    public bool HasNew { get; set; }

    [Preserve]
    [JsonPropertyName("free_refresh_remaining")]
    public int FreeRefreshRemaining { get; set; }

    [Preserve]
    [JsonPropertyName("free_refresh_granted_max")]
    public int FreeRefreshGrantedMax { get; set; }

    [Preserve]
    [JsonPropertyName("refresh_count")]
    public long RefreshCount { get; set; }

    [Preserve]
    [JsonPropertyName("purchase_count")]
    public long PurchaseCount { get; set; }

    [Preserve]
    [JsonPropertyName("spent_ether")]
    public long SpentEther { get; set; }
}
