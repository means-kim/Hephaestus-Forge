using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 최종 확률과 단계별 내역
[Preserve]
public class EnhanceOddsDto
{
    [Preserve]
    [JsonPropertyName("probabilities")]
    public EnhanceRatesDto Probabilities { get; set; }

    [Preserve]
    [JsonPropertyName("steps")]
    public EnhanceStepDto[] Steps { get; set; }
}
