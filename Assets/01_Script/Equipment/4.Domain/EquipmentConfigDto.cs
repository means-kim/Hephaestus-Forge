using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 equipment/equipment_config
[Preserve]
public class EquipmentConfigDto
{
    public const string SystemType = "equipment";
    public const string ContentId = "equipment_config";

    [Preserve]
    [JsonPropertyName("min_level")]
    public int MinLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_level")]
    public int MaxLevel { get; set; }

    [Preserve]
    [JsonPropertyName("base_initial_level")]
    public int BaseInitialLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_initial_level")]
    public int MaxInitialLevel { get; set; }

    [Preserve]
    [JsonPropertyName("appearance_interval")]
    public int AppearanceInterval { get; set; }

    [Preserve]
    [JsonPropertyName("glow_emission_gain")]
    public float GlowEmissionGain { get; set; }

    [Preserve]
    [JsonPropertyName("glow_scale_gain")]
    public float GlowScaleGain { get; set; }

    // 일반 신규 장비 지급 연출 시간(초)
    [Preserve]
    [JsonPropertyName("new_equipment_duration")]
    public float NewEquipmentDuration { get; set; }
}
