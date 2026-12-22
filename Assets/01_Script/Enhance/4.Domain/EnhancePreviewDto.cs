using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버가 계산한 다음 강화의 확률과 비용
[Preserve]
public class EnhancePreviewDto : EnhanceOddsDto
{
    [Preserve]
    [JsonPropertyName("equipment_id")]
    public Guid EquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("is_final")]
    public bool IsFinal { get; set; }

    // 무료여도 원래 비용이다.
    [Preserve]
    [JsonPropertyName("cost")]
    public long Cost { get; set; }

    [Preserve]
    [JsonPropertyName("is_free")]
    public bool IsFree { get; set; }

    // final_enhance, R12, SB02, R08. 유료면 null이다.
    [Preserve]
    [JsonPropertyName("free_source")]
    public string FreeSource { get; set; }

    [Preserve]
    [JsonPropertyName("is_affordable")]
    public bool IsAffordable { get; set; }

    [Preserve]
    [JsonPropertyName("emergency_free_available")]
    public bool IsEmergencyFreeAvailable { get; set; }

    [Preserve]
    [JsonPropertyName("is_special_attempt")]
    public bool IsSpecialAttempt { get; set; }

    // B02가 만료되면 쓸 확률. B02가 없으면 null이다.
    [Preserve]
    [JsonPropertyName("without_timed")]
    public EnhanceOddsDto WithoutTimed { get; set; }
}
