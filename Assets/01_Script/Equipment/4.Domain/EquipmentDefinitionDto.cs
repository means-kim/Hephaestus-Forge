using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 equipment/equipment_definitions. rule_level은 외형 인덱스 0~20이다.
[Preserve]
public class EquipmentDefinitionDto
{
    public const string SystemType = "equipment";
    public const string ContentId = "equipment_definitions";

    [Preserve]
    [JsonPropertyName("equipment_id")]
    public string EquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("appearance_index")]
    public int AppearanceIndex { get; set; }

    [Preserve]
    [JsonPropertyName("required_level")]
    public int RequiredLevel { get; set; }

    [Preserve]
    [JsonPropertyName("name")]
    public string Name { get; set; }

    // 영문 이름이 없으면 null이다.
    [Preserve]
    [JsonPropertyName("name_en")]
    public string NameEn { get; set; }

    [Preserve]
    [JsonPropertyName("grade")]
    public string Grade { get; set; }

    [Preserve]
    [JsonPropertyName("motif")]
    public string Motif { get; set; }

    [Preserve]
    [JsonPropertyName("description")]
    public string Description { get; set; }

    [Preserve]
    [JsonPropertyName("asset_key")]
    public string AssetKey { get; set; }

    [Preserve]
    [JsonPropertyName("display_scale")]
    public float DisplayScale { get; set; }

    [Preserve]
    [JsonPropertyName("base_emission")]
    public float BaseEmission { get; set; }

    // 크기와 발광이 아트 확정 전 임시값인지 여부
    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
