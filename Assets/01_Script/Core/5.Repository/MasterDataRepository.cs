using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Supabase;

// 기획 데이터를 버전 단위로 불러온다.
public class MasterDataRepository
{
    public const string LoadRulesRpc = "get_balance_rules";

    private readonly Client _client;

    public MasterDataRepository(Client client)
    {
        _client = client;
    }

    public virtual UniTask<List<BalanceRuleDto>> LoadRulesAsync(string balanceVersionId)
    {
        var parameters = new Dictionary<string, object> { { "p_balance_version_id", balanceVersionId } };
        return SupabaseRpc.CallAsync<List<BalanceRuleDto>>(_client, LoadRulesRpc, parameters);
    }
}
