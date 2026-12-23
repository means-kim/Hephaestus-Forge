using System.Collections.Generic;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// submit_events 한 번에 보내는 묶음
[Preserve]
public class AnalyticsBatchDto
{
    // 이번 로그인에서 마지막으로 저장한 참여 선택의 순번. 철회하기 전에 모은 묶음을 서버가 거절한다.
    [Preserve]
    [JsonPropertyName("participation_sequence")]
    public int ParticipationSequence { get; set; }

    [Preserve]
    [JsonPropertyName("events")]
    public IReadOnlyList<AnalyticsEventDto> Events { get; set; }
}
