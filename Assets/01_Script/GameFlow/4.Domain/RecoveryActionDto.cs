using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 회생 안내의 첫 행동. 구매나 갱신을 하기 전에 마지막 기회인지 물을 때도 같은 모양으로 보낸다. 종류에 없는 값은 null이다.
[Preserve]
public class RecoveryActionDto
{
    public const string StoreEquipment = "store_equipment";
    public const string SwapEquipment = "swap_equipment";
    public const string SellEquipment = "sell_equipment";
    public const string MoveRelic = "move_relic";
    public const string PurchaseRelic = "purchase_relic";
    public const string RefreshShop = "refresh_shop";

    [Preserve]
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [Preserve]
    [JsonPropertyName("equipment_id")]
    public Guid? EquipmentId { get; set; }

    // 장비 행동은 보관함 칸, 구매는 상품 칸이다. 활성 장비를 팔 때는 null이다.
    [Preserve]
    [JsonPropertyName("slot_index")]
    public int? SlotIndex { get; set; }

    // 판매로 받는 골드
    [Preserve]
    [JsonPropertyName("gold_gain")]
    public long? GoldGain { get; set; }

    [Preserve]
    [JsonPropertyName("relic_id")]
    public string RelicId { get; set; }

    // 교체 구매로 빠지는 유물 칸. 빈칸에 넣으면 null이다.
    [Preserve]
    [JsonPropertyName("replace_relic_slot")]
    public int? ReplaceRelicSlot { get; set; }

    // 교체 환급을 뺀 에테르
    [Preserve]
    [JsonPropertyName("ether_cost")]
    public int? EtherCost { get; set; }
}
