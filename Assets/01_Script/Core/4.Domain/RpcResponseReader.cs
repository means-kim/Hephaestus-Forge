using System.Text.Json;

// 게임 RPC의 응답을 읽는다. 회차는 여러 행동의 응답에서 끝날 수 있으므로 결과를 한곳에서 꺼낸다.
public static class RpcResponseReader
{
    private const string RunResultKey = "\"run_result\"";

    public static RpcResponseDto<TResult> Read<TResult>(string json)
    {
        var response = JsonSerializer.Deserialize<RpcResponseDto<TResult>>(json);
        if (json.Contains(RunResultKey))
        {
            response.RunResult = JsonSerializer.Deserialize<RpcResponseDto<EndingProgressDto>>(json).Result?.Report;
        }

        return response;
    }
}
