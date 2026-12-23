using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RunStatisticsDto
{
    [Preserve]
    [JsonPropertyName("attempt_count")]
    public long AttemptCount { get; set; }

    [Preserve]
    [JsonPropertyName("free_attempt_count")]
    public long FreeAttemptCount { get; set; }

    [Preserve]
    [JsonPropertyName("success_count")]
    public long SuccessCount { get; set; }

    [Preserve]
    [JsonPropertyName("great_success_count")]
    public long GreatSuccessCount { get; set; }

    [Preserve]
    [JsonPropertyName("failure_count")]
    public long FailureCount { get; set; }

    [Preserve]
    [JsonPropertyName("slip_count")]
    public long SlipCount { get; set; }

    [Preserve]
    [JsonPropertyName("great_failure_count")]
    public long GreatFailureCount { get; set; }

    [Preserve]
    [JsonPropertyName("destruction_count")]
    public long DestructionCount { get; set; }

    [Preserve]
    [JsonPropertyName("protection_count")]
    public long ProtectionCount { get; set; }

    [Preserve]
    [JsonPropertyName("max_combo")]
    public int MaxCombo { get; set; }

    [Preserve]
    [JsonPropertyName("run_gold_earned")]
    public long RunGoldEarned { get; set; }

    [Preserve]
    [JsonPropertyName("run_gold_spent")]
    public long RunGoldSpent { get; set; }

    [Preserve]
    [JsonPropertyName("run_ether_earned")]
    public long RunEtherEarned { get; set; }

    [Preserve]
    [JsonPropertyName("run_ether_spent")]
    public long RunEtherSpent { get; set; }

    [Preserve]
    [JsonPropertyName("run_sale_ether_earned")]
    public long RunSaleEtherEarned { get; set; }

    [Preserve]
    [JsonPropertyName("final_attempt_count")]
    public long FinalAttemptCount { get; set; }

    [Preserve]
    [JsonPropertyName("final_destruction_count")]
    public long FinalDestructionCount { get; set; }
}
