using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 기획 데이터 enhancement/enhance_probabilities. 단계마다 한 행이다.
[Preserve]
public class EnhanceProbabilityDto : EnhanceRatesDto
{
    public const string ContentId = "enhance_probabilities";

    [Preserve]
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [Preserve]
    [JsonPropertyName("is_placeholder")]
    public bool IsPlaceholder { get; set; }
}
