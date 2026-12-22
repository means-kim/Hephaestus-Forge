using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class CodexConfigDto
{
    [Preserve]
    [JsonPropertyName("equipment_target")]
    public int EquipmentTarget { get; set; }

    [Preserve]
    [JsonPropertyName("relic_target")]
    public int RelicTarget { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_target")]
    public int SynergyTarget { get; set; }

    [Preserve]
    [JsonPropertyName("buff_target")]
    public int BuffTarget { get; set; }

    [Preserve]
    [JsonPropertyName("equipment_gold")]
    public int EquipmentGold { get; set; }

    [Preserve]
    [JsonPropertyName("complete_gold")]
    public int CompleteGold { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_ether")]
    public int SynergyEther { get; set; }

    [Preserve]
    [JsonPropertyName("synergy_completion_ether")]
    public int SynergyCompletionEther { get; set; }

    [Preserve]
    [JsonPropertyName("relic_refresh")]
    public int RelicRefresh { get; set; }

    [Preserve]
    [JsonPropertyName("complete_refresh")]
    public int CompleteRefresh { get; set; }

    [Preserve]
    [JsonPropertyName("buff_bonus")]
    public decimal BuffBonus { get; set; }

    [Preserve]
    [JsonPropertyName("buff_completion_bonus")]
    public decimal BuffCompletionBonus { get; set; }

    [Preserve]
    [JsonPropertyName("rare_cap")]
    public decimal RareCap { get; set; }

    [Preserve]
    [JsonPropertyName("legendary_cap")]
    public decimal LegendaryCap { get; set; }

    [Preserve]
    [JsonPropertyName("cover_seconds")]
    public float CoverSeconds { get; set; }

    [Preserve]
    [JsonPropertyName("registration_seconds")]
    public float RegistrationSeconds { get; set; }

    [Preserve]
    [JsonPropertyName("category_seconds")]
    public float CategorySeconds { get; set; }

    [Preserve]
    [JsonPropertyName("complete_seconds")]
    public float CompleteSeconds { get; set; }
}
