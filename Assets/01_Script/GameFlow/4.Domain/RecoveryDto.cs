using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 한 번 더 강화할 수 있는지 서버가 판정한 결과
[Preserve]
public class RecoveryDto
{
    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("gold")]
    public long Gold { get; set; }

    // 활성 장비의 강화 비용. 무료 효과를 쓰기 전의 값이다.
    [Preserve]
    [JsonPropertyName("cost")]
    public long Cost { get; set; }

    [Preserve]
    [JsonPropertyName("shortage")]
    public long Shortage { get; set; }

    // 확정 경로가 없고 판매 보너스나 상점 갱신의 운에 달렸다.
    [Preserve]
    [JsonPropertyName("is_chance")]
    public bool IsChance { get; set; }

    // 회생 안내가 아니면 null이다.
    [Preserve]
    [JsonPropertyName("first_action")]
    public RecoveryActionDto FirstAction { get; set; }

    public bool IsReady => Status == "ready";

    public bool IsRecoverable => Status == "recoverable";

    // 모든 방법이 사라져 서버가 게임 오버로 마감했다.
    public bool IsExhausted => Status == "exhausted";
}
