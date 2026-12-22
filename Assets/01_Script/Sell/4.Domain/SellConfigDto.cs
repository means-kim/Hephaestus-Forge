using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 판매 공통 규칙
[Preserve]
public class SellConfigDto
{
    public const string SystemType = "sale";
    public const string ContentId = "sell_config";

    [Preserve]
    [JsonPropertyName("sale_duration")]
    public float SaleDuration { get; set; }

    [Preserve]
    [JsonPropertyName("confirm_level")]
    public int ConfirmLevel { get; set; }

    [Preserve]
    [JsonPropertyName("special_confirm_level")]
    public int SpecialConfirmLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_sell_level")]
    public int MaxSellLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_sale_multiplier")]
    public decimal MaxSaleMultiplier { get; set; }

    [Preserve]
    [JsonPropertyName("max_bulk_sale_count")]
    public int MaxBulkSaleCount { get; set; }
}
