using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using Supabase;

// 공통 형식으로 게임 RPC를 호출한다.
public class GameRpcRepository
{
    private readonly Client _client;

    public GameRpcRepository(Client client)
    {
        _client = client;
    }

    public async UniTask<RpcResponseDto<TResult>> CallAsync<TResult>(string rpcName, RpcRequestDto request)
    {
        var parameters = new Dictionary<string, object>
        {
            { "p_request_id", request.RequestId },
            { "p_run_id", request.RunId },
            { "p_session_id", request.SessionId },
            { "p_expected_version", request.ExpectedVersion },
            { "p_payload", request.Payload }
        };
        var response = await _client.Rpc(rpcName, parameters);
        return JsonSerializer.Deserialize<RpcResponseDto<TResult>>(response.Content);
    }
}
