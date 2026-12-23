using System.Text.Json.Serialization;
using UnityEngine.Scripting;

[Preserve]
public class RunResultDto
{
    [Preserve]
    [JsonPropertyName("run_id")]
    public string RunId { get; set; }

    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("ending_phase")]
    public string EndingPhase { get; set; }

    [Preserve]
    [JsonPropertyName("elapsed_ms")]
    public long ElapsedMs { get; set; }

    [Preserve]
    [JsonPropertyName("clear_ms")]
    public long? ClearMs { get; set; }

    [Preserve]
    [JsonPropertyName("statistics")]
    public RunStatisticsDto Statistics { get; set; }

    [Preserve]
    [JsonPropertyName("initial_growth")]
    public CodexGrowthDto InitialGrowth { get; set; }

    [Preserve]
    [JsonPropertyName("final_state")]
    public RunFinalStateDto FinalState { get; set; }
}
