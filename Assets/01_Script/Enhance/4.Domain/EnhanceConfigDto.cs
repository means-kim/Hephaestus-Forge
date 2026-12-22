using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 enhancement/enhance_config
[Preserve]
public class EnhanceConfigDto
{
    public const string SystemType = "enhancement";
    public const string ContentId = "enhance_config";

    [Preserve]
    [JsonPropertyName("min_level")]
    public int MinLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_level")]
    public int MaxLevel { get; set; }

    [Preserve]
    [JsonPropertyName("base_cost")]
    public long BaseCost { get; set; }

    [Preserve]
    [JsonPropertyName("cost_growth_rate")]
    public decimal CostGrowthRate { get; set; }

    [Preserve]
    [JsonPropertyName("cost_section_interval")]
    public int CostSectionInterval { get; set; }

    [Preserve]
    [JsonPropertyName("great_success_refund_rate")]
    public decimal GreatSuccessRefundRate { get; set; }

    [Preserve]
    [JsonPropertyName("min_success_rate")]
    public decimal MinSuccessRate { get; set; }

    [Preserve]
    [JsonPropertyName("max_success_rate")]
    public decimal MaxSuccessRate { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_max_success_rate")]
    public decimal SynergyMaxSuccessRate { get; set; }

    [Preserve]
    [JsonPropertyName("max_destroy_rate")]
    public decimal MaxDestroyRate { get; set; }

    [Preserve]
    [JsonPropertyName("final_success_rate")]
    public decimal FinalSuccessRate { get; set; }

    [Preserve]
    [JsonPropertyName("final_destroy_rate")]
    public decimal FinalDestroyRate { get; set; }

    [Preserve]
    [JsonPropertyName("final_max_success_rate")]
    public decimal FinalMaxSuccessRate { get; set; }

    [Preserve]
    [JsonPropertyName("final_min_destroy_rate")]
    public decimal FinalMinDestroyRate { get; set; }

    [Preserve]
    [JsonPropertyName("min_target_level")]
    public int MinTargetLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_target_level")]
    public int MaxTargetLevel { get; set; }

    // 입력을 접수한 때부터 다음 입력까지의 최소 시간(초)
    [Preserve]
    [JsonPropertyName("input_cooldown")]
    public float InputCooldown { get; set; }

    [Preserve]
    [JsonPropertyName("evolution_cooldown")]
    public float EvolutionCooldown { get; set; }

    // 응답을 받은 때부터 타격까지의 시간(초)
    [Preserve]
    [JsonPropertyName("hammer_strike_time")]
    public float HammerStrikeTime { get; set; }

    [Preserve]
    [JsonPropertyName("special_interval")]
    public int SpecialInterval { get; set; }

    [Preserve]
    [JsonPropertyName("special_effect_duration")]
    public float SpecialEffectDuration { get; set; }
}
