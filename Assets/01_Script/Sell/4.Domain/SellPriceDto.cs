using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화 단계 하나의 기본 판매가와 에테르. 밸런스 검토용 열은 읽지 않는다
[Preserve]
public class SellPriceDto
{
    public const string ContentId = "sell_price_table";

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("base_sell_price")]
    public long BaseSellPrice { get; set; }

    [Preserve]
    [JsonPropertyName("base_ether_reward")]
    public int BaseEtherReward { get; set; }
}
