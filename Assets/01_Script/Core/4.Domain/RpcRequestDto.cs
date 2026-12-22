using System.Text.Json;

// 게임 RPC의 공통 요청
public class RpcRequestDto
{
    public RpcRequestDto(string requestId, string runId, string sessionId, long? expectedVersion, object payload)
    {
        RequestId = requestId;
        RunId = runId;
        SessionId = sessionId;
        ExpectedVersion = expectedVersion;
        // 재시도 사이에 원본 객체가 바뀌어도 같은 내용을 보내도록 만들 때의 값을 복사한다.
        Payload = JsonSerializer.SerializeToElement(payload);
    }

    public string RequestId { get; }

    // 새 게임처럼 기존 회차가 없는 요청은 null이다.
    public string RunId { get; }

    public string SessionId { get; }

    public long? ExpectedVersion { get; }

    public JsonElement Payload { get; }
}
