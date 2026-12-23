using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 서버로 보내는 이벤트 한 건. 로그인 ID나 인증 정보를 담는 필드는 만들지 않는다.
[Preserve]
public class AnalyticsEventDto
{
    // 다시 보내도 바뀌지 않는다. 서버가 이 값으로 중복을 막는다.
    [Preserve]
    [JsonPropertyName("event_id")]
    public string EventId { get; set; }

    [Preserve]
    [JsonPropertyName("event_type")]
    public string EventType { get; set; }

    [Preserve]
    [JsonPropertyName("event_sequence")]
    public long EventSequence { get; set; }

    // UTC 시각(ISO 8601)
    [Preserve]
    [JsonPropertyName("occurred_at")]
    public string OccurredAt { get; set; }

    // 회차 밖에서 생긴 이벤트는 회차와 시간이 null이다.
    [Preserve]
    [JsonPropertyName("run_id")]
    public string RunId { get; set; }

    [Preserve]
    [JsonPropertyName("elapsed_ms")]
    public long? ElapsedMs { get; set; }

    [Preserve]
    [JsonPropertyName("active_ms")]
    public long? ActiveMs { get; set; }

    [Preserve]
    [JsonPropertyName("content_id")]
    public string ContentId { get; set; }

    [Preserve]
    [JsonPropertyName("request_id")]
    public string RequestId { get; set; }

    [Preserve]
    [JsonPropertyName("data")]
    public AnalyticsEventDataDto Data { get; set; }
}
