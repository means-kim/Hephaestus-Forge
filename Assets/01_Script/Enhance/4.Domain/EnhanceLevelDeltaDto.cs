using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 enhancement/enhance_level_deltas
[Preserve]
public class EnhanceLevelDeltaDto
{
    public const string ContentId = "enhance_level_deltas";

    // great_success, great_failure
    [Preserve]
    [JsonPropertyName("result_type")]
    public string ResultType { get; set; }

    [Preserve]
    [JsonPropertyName("level_delta")]
    public int LevelDelta { get; set; }

    [Preserve]
    [JsonPropertyName("weight")]
    public decimal Weight { get; set; }
}
