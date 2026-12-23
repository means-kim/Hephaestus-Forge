using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine.Scripting;

// 게임 RPC의 공통 응답
[Preserve]
public class RpcResponseDto<TResult>
{
    [Preserve]
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [Preserve]
    [JsonPropertyName("request_id")]
    public string RequestId { get; set; }

    [Preserve]
    [JsonPropertyName("save_version")]
    public long? SaveVersion { get; set; }

    [Preserve]
    [JsonPropertyName("result")]
    public TResult Result { get; set; }

    // 이번 요청으로 회차가 끝났으면 그 결과. RpcResponseReader가 result.run_result에서 꺼낸다.
    [JsonIgnore]
    public RunResultDto RunResult { get; set; }

    // 바뀐 상태. 기능마다 자기 부분만 꺼내 자기 DTO로 바꾼다.
    [Preserve]
    [JsonPropertyName("state_changes")]
    public JsonElement StateChanges { get; set; }

    [Preserve]
    [JsonPropertyName("error_code")]
    public string ErrorCode { get; set; }

    [Preserve]
    [JsonPropertyName("message")]
    public string Message { get; set; }
}
