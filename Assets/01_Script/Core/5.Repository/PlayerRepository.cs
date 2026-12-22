using System.Collections.Generic;
using System.Text.Json;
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

    public async UniTask<RpcResponseDto<PlayerStateDto>> InitializeAsync(string requestId)
    {
        var parameters = new Dictionary<string, object> { { "p_request_id", requestId } };
        var response = await _client.Rpc("initialize_player", parameters);
        return JsonSerializer.Deserialize<RpcResponseDto<PlayerStateDto>>(response.Content);
    }
}
