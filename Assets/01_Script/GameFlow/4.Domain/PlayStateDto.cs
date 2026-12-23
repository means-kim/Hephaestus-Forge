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

    // 버프 획득 연출의 시청 이력. 지원을 확인한 서버에만 보낸다.
    [Preserve]
    [JsonPropertyName("presentation_state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BuffPresentationDto Presentation { get; set; }

    [Preserve]
    [JsonPropertyName("codex")]
    public CodexProgressDto Codex { get; set; }

    // 타이틀 이동을 위한 저장에만 보낸다.
    [Preserve]
    [JsonPropertyName("suspend")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Suspend { get; set; }
}
