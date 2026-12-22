using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 판매 한 번의 결과. 강화의 자동 판매와 판매 후 보관도 같은 모양으로 받는다
[Preserve]
public class SellResponseDto
{
    // active, stored, bulk, auto
    [Preserve]
    [JsonPropertyName("sale_type")]
    public string SaleType { get; set; }

    [Preserve]
    [JsonPropertyName("sold")]
    public SoldItemDto[] Sold { get; set; }

    [Preserve]
    [JsonPropertyName("total_gold")]
    public long TotalGold { get; set; }

    [Preserve]
    [JsonPropertyName("gold_overflow")]
    public long GoldOverflow { get; set; }

    [Preserve]
    [JsonPropertyName("total_ether")]
    public int TotalEther { get; set; }

    [Preserve]
    [JsonPropertyName("ether_overflow")]
    public int EtherOverflow { get; set; }

    [Preserve]
    [JsonPropertyName("is_shop_refreshed")]
    public bool IsShopRefreshed { get; set; }

    [Preserve]
    [JsonPropertyName("new_equipment_id")]
    public Guid? NewEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("is_combo_reset")]
    public bool IsComboReset { get; set; }
}
