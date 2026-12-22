using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 이번 회차의 재화 통계
[Preserve]
public class CurrencyRunStatsDto : CurrencyLifetimeStatsDto
{
    // 판매로 실제로 받은 에테르. 초기 지급과 교체 반환은 들어가지 않는다.
    [Preserve]
    [JsonPropertyName("sale_ether_earned")]
    public long SaleEtherEarned { get; set; }
}
