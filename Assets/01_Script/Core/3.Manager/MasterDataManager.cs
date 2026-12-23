using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// 현재 회차의 기획 데이터를 메모리에 둔다.
public class MasterDataManager
{
    private readonly MasterDataRepository _masterDataRepository;
    private readonly AuthManager _authManager;
    private readonly RequestManager _requestManager;

    public MasterDataManager(
        MasterDataRepository masterDataRepository, AuthManager authManager, RequestManager requestManager)
    {
        _masterDataRepository = masterDataRepository;
        _authManager = authManager;
        _requestManager = requestManager;
    }

    // 회차에 들어가기 전에는 null이다. 회차마다 바뀌므로 다른 객체에 보관하지 않고 여기서 읽는다.
    public BalanceRuleSet Rules { get; private set; }

    // 회차에 들어갈 때 서버가 알려 준 회차의 버전으로 부른다. 같은 버전은 다시 받지 않는다.
    public async UniTask LoadAsync(string balanceVersionId)
    {
        if (string.IsNullOrWhiteSpace(balanceVersionId))
        {
            throw new InvalidOperationException("회차의 밸런스 버전이 없습니다.");
        }
        if (Rules?.VersionId == balanceVersionId)
        {
            return;
        }

        PlayerStateDto owner = _authManager.Player;
        async UniTask<List<BalanceRuleDto>> LoadForOwnerAsync()
        {
            if (owner != _authManager.Player)
            {
                throw new RequestAbandonedException(null);
            }
            try
            {
                return await _authManager.CallWithSessionAsync(() => _masterDataRepository.LoadRulesAsync(balanceVersionId));
            }
            catch (RequestFailedException exception) when (owner != _authManager.Player)
            {
                throw new RequestAbandonedException(exception);
            }
        }

        List<BalanceRuleDto> rules = await _requestManager.ExecuteAsync(MasterDataRepository.LoadRulesRpc, LoadForOwnerAsync);
        if (owner != _authManager.Player)
        {
            throw new RequestAbandonedException(null);
        }
        // 최신 버전으로 대신하면 진행 중인 회차의 규칙이 바뀌므로 멈춘다.
        if (rules == null || rules.Count == 0 || rules.Exists(row => row == null))
        {
            throw new InvalidOperationException($"밸런스 {balanceVersionId}을(를) 불러올 수 없습니다.");
        }

        var candidate = new BalanceRuleSet(balanceVersionId, rules);
        candidate.ValidateRequiredLevels();
        // 구버전은 구간 수가 다르다. 0콤보부터 사용할 수 있는 규칙인지 교체 전에 확인한다.
        var tiers = candidate.GetAll(EnhanceConfigDto.SystemType, EnhanceComboTierDto.ContentId);
        int previous = 0;
        for (int i = 0; i < tiers.Count; i++)
        {
            var data = tiers[i].RuleData;
            if (!data.TryGetProperty("tier", out var tier) || !tier.TryGetInt32(out int index) || index != i ||
                !data.TryGetProperty("min_combo", out var minimum) || !minimum.TryGetInt32(out int value) ||
                (i == 0 ? value != 0 : value <= previous))
            {
                throw new InvalidOperationException($"밸런스 {balanceVersionId}의 콤보 구간이 올바르지 않습니다.");
            }
            previous = value;
        }

        Rules = candidate;
    }
}
