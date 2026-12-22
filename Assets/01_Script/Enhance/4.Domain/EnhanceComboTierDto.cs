using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 enhancement/enhance_combo_tiers
[Preserve]
public class EnhanceComboTierDto
{
    public const string ContentId = "enhance_combo_tiers";

    [Preserve]
    [JsonPropertyName("min_combo")]
    public int MinCombo { get; set; }

    [Preserve]
    [JsonPropertyName("tier")]
    public int Tier { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
