using System;
using System.Text.Json;

// 서버가 확정한 재화 상태를 보관한다. 클라이언트에서 값을 계산해 바꾸지 않는다.
public class CurrencyManager
{
    private const string StateKey = "currency";

    private readonly MasterDataManager _masterDataManager;
    private long _enhanceCost;
    private bool _isEnhanceFree;

    public CurrencyManager(MasterDataManager masterDataManager)
    {
        _masterDataManager = masterDataManager;
    }

    // 잔액이나 다음 강화 비용이 바뀌면 알린다. 첫 응답을 받기 전에는 부르지 않는다.
    public event Action Changed;

    // 회차에 들어가기 전에는 null이다.
    public CurrencyBalance Balance { get; private set; }

    public CurrencyStatistics RunStatistics { get; private set; }

    public CurrencyStatistics LifetimeStatistics { get; private set; }

    public CurrencyConfigDto Config =>
        _masterDataManager.Rules.Get<CurrencyConfigDto>(CurrencyConfigDto.SystemType, CurrencyConfigDto.ContentId);

    public GoldState GoldState =>
        GoldStateJudge.Judge(Balance.Gold, _enhanceCost, _isEnhanceFree, Config.GoldWarningMultiplier);

    // 각 기능은 응답의 state_changes를 그대로 넘긴다. 재화가 바뀌지 않은 응답이면 무시한다.
    public void ApplyStateChanges(JsonElement stateChanges)
    {
        if (stateChanges.TryGetProperty(StateKey, out JsonElement currency))
        {
            ApplySnapshot(currency.Deserialize<CurrencySnapshotDto>());
        }
    }

    public void ApplySnapshot(CurrencySnapshotDto snapshot)
    {
        Balance = new CurrencyBalance(snapshot);
        RunStatistics = new CurrencyStatistics(snapshot.RunStats);
        LifetimeStatistics = new CurrencyStatistics(snapshot.LifetimeStats);
        Changed?.Invoke();
    }

    // 강화가 서버의 다음 강화 미리보기를 받을 때마다 부른다. 부르기 전에는 비용 0으로 보고 경고하지 않는다.
    public void SetEnhanceCost(long cost, bool isFree)
    {
        _enhanceCost = cost;
        _isEnhanceFree = isFree;
        if (Balance != null)
        {
            Changed?.Invoke();
        }
    }

    public bool CanSpend(CurrencyType type, long amount)
    {
        return Balance.CanSpend(type, amount);
    }
}
