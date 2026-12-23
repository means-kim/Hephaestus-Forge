using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 강화 한 번에 쓰거나 새로 얻은 시너지 일회성 효과
[Preserve]
public class EnhanceSynergyDto
{
    // SB01~SB04
    [Preserve]
    [JsonPropertyName("consumed")]
    public string[] Consumed { get; set; }

    [Preserve]
    [JsonPropertyName("granted")]
    public PendingEffectDto[] Granted { get; set; }
}
