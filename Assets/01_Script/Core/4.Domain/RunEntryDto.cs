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

    public bool HasRunInProgress => Run?.IsInProgress == true;
}
