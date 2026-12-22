using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버가 확정한 재화 상태. 응답의 state_changes.currency로 받는다.
[Preserve]
public class CurrencySnapshotDto
{
    [Preserve]
    [JsonPropertyName("gold")]
    public long Gold { get; set; }

    [Preserve]
    [JsonPropertyName("ether")]
    public int Ether { get; set; }

    [Preserve]
    [JsonPropertyName("run_initial_gold")]
    public long RunInitialGold { get; set; }

    [Preserve]
    [JsonPropertyName("run_initial_ether")]
    public int RunInitialEther { get; set; }

    [Preserve]
    [JsonPropertyName("run_stats")]
    public CurrencyRunStatsDto RunStats { get; set; }

    [Preserve]
    [JsonPropertyName("lifetime_stats")]
    public CurrencyLifetimeStatsDto LifetimeStats { get; set; }
}
