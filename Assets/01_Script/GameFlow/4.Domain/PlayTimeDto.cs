using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 회차를 시작한 뒤의 플레이 시간 누계
[Preserve]
public class PlayTimeDto
{
    // 메뉴와 연출을 포함한 전체 시간
    [Preserve]
    [JsonPropertyName("elapsed_ms")]
    public long ElapsedMs { get; set; }

    // 강화하며 보낸 실제 시간
    [Preserve]
    [JsonPropertyName("active_ms")]
    public long ActiveMs { get; set; }
}
