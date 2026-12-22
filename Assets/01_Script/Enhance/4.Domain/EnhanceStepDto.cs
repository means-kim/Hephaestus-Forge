using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 보정을 한 단계 더한 뒤의 확률
[Preserve]
public class EnhanceStepDto : EnhanceRatesDto
{
    // base, relic, synergy, buff
    [Preserve]
    [JsonPropertyName("stage")]
    public string Stage { get; set; }
}
