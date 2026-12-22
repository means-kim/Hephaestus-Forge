using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화 결과 6가지의 확률. 0.05는 5%다.
[Preserve]
public class EnhanceRatesDto
{
    [Preserve]
    [JsonPropertyName("great_success")]
    public decimal GreatSuccess { get; set; }

    [Preserve]
    [JsonPropertyName("success")]
    public decimal Success { get; set; }

    [Preserve]
    [JsonPropertyName("failure")]
    public decimal Failure { get; set; }

    [Preserve]
    [JsonPropertyName("slip")]
    public decimal Slip { get; set; }

    [Preserve]
    [JsonPropertyName("great_failure")]
    public decimal GreatFailure { get; set; }

    [Preserve]
    [JsonPropertyName("destroy")]
    public decimal Destroy { get; set; }
}
