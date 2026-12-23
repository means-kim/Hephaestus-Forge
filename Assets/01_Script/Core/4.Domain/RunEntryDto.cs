using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// start_game과 load_game의 결과
[Preserve]
public class RunEntryDto
{
    // 저장이 없으면 null이다.
    [Preserve]
    [JsonPropertyName("run")]
    public RunSummaryDto Run { get; set; }

    [Preserve]
    [JsonPropertyName("is_codex_complete")]
    public bool IsCodexComplete { get; set; }

    // 끝났지만 아직 확인하지 않은 회차의 결과. 없으면 null이다.
    [Preserve]
    [JsonPropertyName("run_result")]
    public RunResultDto RunResult { get; set; }

    // 손상된 저장을 직전 백업으로 복구했다.
    [Preserve]
    [JsonPropertyName("save_recovered")]
    public bool SaveRecovered { get; set; }

    public bool HasRunInProgress => Run?.IsInProgress == true;
}
