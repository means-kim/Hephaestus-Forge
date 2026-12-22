using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class UserRelicDto
{
    [Preserve]
    [JsonPropertyName("instance_id")]
    public string InstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("slot_index")]
    public int SlotIndex { get; set; }

    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    [Preserve]
    [JsonPropertyName("purchase_price")]
    public int PurchasePrice { get; set; }

    [Preserve]
    [JsonPropertyName("consumed_uses")]
    public int ConsumedUses { get; set; }

    [Preserve]
    [JsonPropertyName("current_charges")]
    public int CurrentCharges { get; set; }

    [Preserve]
    [JsonPropertyName("trigger_progress")]
    public int TriggerProgress { get; set; }

    [Preserve]
    [JsonPropertyName("growth_count")]
    public int GrowthCount { get; set; }

    [Preserve]
    [JsonPropertyName("free_stock")]
    public int FreeStock { get; set; }

    [Preserve]
    [JsonPropertyName("free_stock_order")]
    public long? FreeStockOrder { get; set; }

    [Preserve]
    [JsonPropertyName("acquired_at")]
    public string AcquiredAt { get; set; }

    [Preserve]
    [JsonPropertyName("multiplier")]
    public decimal? Multiplier { get; set; }

    [Preserve]
    [JsonPropertyName("max_uses")]
    public int? MaxUses { get; set; }

    [Preserve]
    [JsonPropertyName("max_charges")]
    public int? MaxCharges { get; set; }

    [Preserve]
    [JsonPropertyName("interval")]
    public int? Interval { get; set; }

    public UserRelicDto AtSlot(int slot)
    {
        var copy = (UserRelicDto)MemberwiseClone();
        copy.SlotIndex = slot;
        return copy;
    }
}
