using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using Supabase;

// 기획 데이터를 버전 단위로 불러온다.
public class MasterDataRepository
{
    private readonly Client _client;

    public MasterDataRepository(Client client)
    {
        _client = client;
    }

    public async UniTask<List<BalanceRuleDto>> LoadRulesAsync(string balanceVersionId)
    {
        var parameters = new Dictionary<string, object> { { "p_balance_version_id", balanceVersionId } };
        var response = await _client.Rpc("get_balance_rules", parameters);
        return JsonSerializer.Deserialize<List<BalanceRuleDto>>(response.Content);
    }
}
