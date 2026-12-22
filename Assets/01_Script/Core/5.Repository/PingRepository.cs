using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using Supabase;

// 로그인한 유저로 테스트 RPC를 호출한다.
public class PingRepository
{
    private readonly Client _client;

    public PingRepository(Client client)
    {
        _client = client;
    }

    public async UniTask<PingResponseDto> PingAsync(string requestId)
    {
        var parameters = new Dictionary<string, object> { { "p_request_id", requestId } };
        var response = await _client.Rpc("ping_auth", parameters);
        return JsonSerializer.Deserialize<PingResponseDto>(response.Content);
    }
}
