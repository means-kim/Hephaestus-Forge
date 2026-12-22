using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버가 정산한 장비 한 개
[Preserve]
public class SoldItemDto
{
    [Preserve]
    [JsonPropertyName("equipment_id")]
    public Guid EquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    [Preserve]
    [JsonPropertyName("base_price")]
    public long BasePrice { get; set; }

    [Preserve]
    [JsonPropertyName("bonus_multiplier")]
    public decimal BonusMultiplier { get; set; }

    [Preserve]
    [JsonPropertyName("extra_triggered")]
    public bool IsExtraTriggered { get; set; }

    [Preserve]
    [JsonPropertyName("gold")]
    public long Gold { get; set; }

    [Preserve]
    [JsonPropertyName("ether")]
    public int Ether { get; set; }
}
