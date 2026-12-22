using System;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 응답의 state_changes.enhance
[Preserve]
public class EnhanceStateDto
{
    [Preserve]
    [JsonPropertyName("combo")]
    public int Combo { get; set; }

    // 99강에서 멈춘 장비
    [Preserve]
    [JsonPropertyName("paused_equipment_id")]
    public Guid? PausedEquipmentId { get; set; }

    [Preserve]
    [JsonPropertyName("consecutive_failure_count")]
    public int ConsecutiveFailureCount { get; set; }

    [Preserve]
    [JsonPropertyName("attempt_count")]
    public long AttemptCount { get; set; }

    [Preserve]
    [JsonPropertyName("free_attempt_count")]
    public long FreeAttemptCount { get; set; }

    [Preserve]
    [JsonPropertyName("target_level")]
    public int? TargetLevel { get; set; }

    [Preserve]
    [JsonPropertyName("target_enabled")]
    public bool IsTargetEnabled { get; set; }

    // 활성 장비가 없거나 회차가 끝났으면 null이다.
    [Preserve]
    [JsonPropertyName("preview")]
    public EnhancePreviewDto Preview { get; set; }
}
