using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 모든 회차를 합친 재화 통계
[Preserve]
public class CurrencyLifetimeStatsDto
{
    [Preserve]
    [JsonPropertyName("gold_earned")]
    public long GoldEarned { get; set; }

    [Preserve]
    [JsonPropertyName("gold_spent")]
    public long GoldSpent { get; set; }

    [Preserve]
    [JsonPropertyName("ether_earned")]
    public long EtherEarned { get; set; }

    [Preserve]
    [JsonPropertyName("ether_spent")]
    public long EtherSpent { get; set; }
}
