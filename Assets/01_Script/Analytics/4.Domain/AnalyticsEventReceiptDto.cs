using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 이벤트 한 건의 처리 결과
[Preserve]
public class AnalyticsEventReceiptDto
{
    private const string RetryStatus = "retry";

    [Preserve]
    [JsonPropertyName("event_id")]
    public string EventId { get; set; }

    // saved, duplicate, rejected, retry
    [Preserve]
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [Preserve]
    [JsonPropertyName("reason")]
    public string Reason { get; set; }

    // 저장, 중복, 확정 거절은 모두 끝난 것으로 본다.
    [JsonIgnore]
    public bool NeedsRetry => Status == RetryStatus;
}
