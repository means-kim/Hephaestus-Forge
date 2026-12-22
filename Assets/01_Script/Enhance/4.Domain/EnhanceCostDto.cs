using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 enhancement/enhance_costs. 단계마다 한 행이다.
[Preserve]
public class EnhanceCostDto
{
    public const string ContentId = "enhance_costs";

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("section_multiplier")]
    public decimal SectionMultiplier { get; set; }

    [Preserve]
    [JsonPropertyName("cost")]
    public long Cost { get; set; }

    [Preserve]
    [JsonPropertyName("cumulative_cost")]
    public long CumulativeCost { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
