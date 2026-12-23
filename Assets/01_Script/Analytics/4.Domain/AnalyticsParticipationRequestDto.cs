using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 참여 변경 요청의 내용
[Preserve]
public class AnalyticsParticipationRequestDto
{
    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("notice_version")]
    public string NoticeVersion { get; set; }

    // 이번 로그인에서 몇 번째 선택인지. 늦게 도착한 이전 선택을 서버가 무시한다.
    [Preserve]
    [JsonPropertyName("sequence")]
    public int Sequence { get; set; }
}
