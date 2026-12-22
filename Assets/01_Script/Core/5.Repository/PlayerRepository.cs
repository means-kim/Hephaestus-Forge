using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Supabase;

// 로그인한 플레이어의 영구 상태를 불러온다.
public class PlayerRepository
{
    private readonly Client _client;

    public PlayerRepository(Client client)
    {
        _client = client;
    }

    public UniTask<RpcResponseDto<PlayerStateDto>> InitializeAsync(string requestId)
    {
        var parameters = new Dictionary<string, object> { { "p_request_id", requestId } };
        return SupabaseRpc.CallAsync<RpcResponseDto<PlayerStateDto>>(_client, "initialize_player", parameters);
    }
}
