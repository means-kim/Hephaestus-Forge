using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 이벤트 종류별 상세 값. 서버가 허용한 필드만 두고, 쓰지 않는 필드는 보내지 않는다.
// 글자는 32자 이하의 식별자만 받으므로 문장이나 로그인 ID를 넣지 않는다.
[Preserve]
public class AnalyticsEventDataDto
{
    // 체류 시간, 홀드 시간, 끊긴 시간
    [Preserve]
    [JsonPropertyName("duration_ms")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DurationMs { get; set; }

    // 직전 강화 입력과의 간격
    [Preserve]
    [JsonPropertyName("interval_ms")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? IntervalMs { get; set; }

    [Preserve]
    [JsonPropertyName("ether")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Ether { get; set; }

    [Preserve]
    [JsonPropertyName("reason")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Reason { get; set; }

    [Preserve]
    [JsonPropertyName("request_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string RequestType { get; set; }

    [Preserve]
    [JsonPropertyName("attempt_index")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? AttemptIndex { get; set; }

    [Preserve]
    [JsonPropertyName("sent_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string SentAt { get; set; }

    [Preserve]
    [JsonPropertyName("received_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ReceivedAt { get; set; }

    [Preserve]
    [JsonPropertyName("latency_ms")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? LatencyMs { get; set; }

    [Preserve]
    [JsonPropertyName("response_code")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResponseCode { get; set; }

    [Preserve]
    [JsonPropertyName("is_success")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsSuccess { get; set; }

    [Preserve]
    [JsonPropertyName("is_timeout")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsTimeout { get; set; }

    [Preserve]
    [JsonPropertyName("retry_count")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetryCount { get; set; }

    [Preserve]
    [JsonPropertyName("input_block_ms")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? InputBlockMs { get; set; }

    [Preserve]
    [JsonPropertyName("error_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ErrorType { get; set; }

    // 오류가 난 기능
    [Preserve]
    [JsonPropertyName("error_system")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string ErrorSystem { get; set; }

    [Preserve]
    [JsonPropertyName("game_state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string GameState { get; set; }

    [Preserve]
    [JsonPropertyName("current_level")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CurrentLevel { get; set; }

    [Preserve]
    [JsonPropertyName("network_state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string NetworkState { get; set; }

    [Preserve]
    [JsonPropertyName("previous_action")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string PreviousAction { get; set; }

    [Preserve]
    [JsonPropertyName("build_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string BuildType { get; set; }
}
