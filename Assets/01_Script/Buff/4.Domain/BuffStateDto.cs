using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 화면에 표시할 일시 효과 하나. 파괴 버프, 시너지 대기 효과와 R12 적립이 같은 모양으로 온다.
[Preserve]
public class BuffStateDto
{
    // destruction, synergy, relic
    [Preserve]
    [JsonPropertyName("source_type")]
    public string SourceType { get; set; }

    // B01~B08, SB01~SB04, R12
    [Preserve]
    [JsonPropertyName("source_id")]
    public string SourceId { get; set; }

    // 파괴 버프에만 있다.
    [Preserve]
    [JsonPropertyName("instance_id")]
    public Guid? InstanceId { get; set; }

    // 파괴 버프에만 있다.
    [Preserve]
    [JsonPropertyName("level")]
    public int? Level { get; set; }

    [Preserve]
    [JsonPropertyName("remaining_uses")]
    public int? RemainingUses { get; set; }

    // B02에만 있다.
    [Preserve]
    [JsonPropertyName("duration_ms")]
    public int? DurationMs { get; set; }

    // B02에만 있다. 서버가 마지막으로 확인한 값이다.
    [Preserve]
    [JsonPropertyName("remaining_ms")]
    public int? RemainingMs { get; set; }

    // B07에만 있다.
    [Preserve]
    [JsonPropertyName("target_level")]
    public int? TargetLevel { get; set; }

    // B04, B07, SB04에만 있다.
    [Preserve]
    [JsonPropertyName("equipment_instance_id")]
    public Guid? EquipmentInstanceId { get; set; }

    [Preserve]
    [JsonPropertyName("acquired_order")]
    public long? AcquiredOrder { get; set; }

    // 다음 강화에 적용할 수 있는지
    [Preserve]
    [JsonPropertyName("applicable")]
    public bool IsApplicable { get; set; }

    // 적용할 수 없는 이유. FINAL_ENHANCE, REPLACED 또는 STORED(보관 장비의 SB04)
    [Preserve]
    [JsonPropertyName("reason")]
    public string Reason { get; set; }
}
