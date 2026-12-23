using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 주기 저장으로 보내는 진행 정보. 바꾸지 않을 항목은 null로 둔다.
[Preserve]
public class PlayStateDto
{
    [Preserve]
    [JsonPropertyName("tutorial")]
    public TutorialHistoryDto Tutorial { get; set; }

    [Preserve]
    [JsonPropertyName("shop")]
    public ShopSeenDto Shop { get; set; }

    [Preserve]
    [JsonPropertyName("play_time")]
    public PlayTimeDto PlayTime { get; set; }

    [Preserve]
    [JsonPropertyName("buff_timer")]
    public BuffTimerSampleDto BuffTimer { get; set; }

    [Preserve]
    [JsonPropertyName("codex")]
    public CodexProgressDto Codex { get; set; }
}
