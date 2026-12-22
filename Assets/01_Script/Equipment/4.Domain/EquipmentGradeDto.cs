using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 equipment/equipment_grades
[Preserve]
public class EquipmentGradeDto
{
    public const string SystemType = "equipment";
    public const string ContentId = "equipment_grades";

    [Preserve]
    [JsonPropertyName("grade")]
    public string Grade { get; set; }

    [Preserve]
    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; }

    [Preserve]
    [JsonPropertyName("sort_order")]
    public int SortOrder { get; set; }

    [Preserve]
    [JsonPropertyName("min_level")]
    public int MinLevel { get; set; }

    [Preserve]
    [JsonPropertyName("max_level")]
    public int MaxLevel { get; set; }

    [Preserve]
    [JsonPropertyName("color_hex")]
    public string ColorHex { get; set; }

    [Preserve]
    [JsonPropertyName("enable_aura")]
    public bool EnableAura { get; set; }

    [Preserve]
    [JsonPropertyName("frame_asset_key")]
    public string FrameAssetKey { get; set; }
}
