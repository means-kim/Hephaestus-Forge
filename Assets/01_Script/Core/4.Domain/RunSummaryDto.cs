using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 저장에 연결된 회차의 요약
[Preserve]
public class RunSummaryDto
{
    private const string InProgress = "in_progress";

    [Preserve]
    [JsonPropertyName("run_id")]
    public string RunId { get; set; }

    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("balance_version_id")]
    public string BalanceVersionId { get; set; }

    [Preserve]
    [JsonPropertyName("resume_count")]
    public int ResumeCount { get; set; }

    [Preserve]
    [JsonPropertyName("highest_level")]
    public int HighestLevel { get; set; }

    [Preserve]
    [JsonPropertyName("forge_stage")]
    public int ForgeStage { get; set; }

    public bool IsInProgress => Status == InProgress;
}
