// 결과 화면에 보여 줄 이번 회차와 전체 누적 재화 통계를 돌려준다.
public class GetRunCurrencyStatisticsUseCase
{
    private readonly CurrencyManager _currencyManager;

    public GetRunCurrencyStatisticsUseCase(CurrencyManager currencyManager)
    {
        _currencyManager = currencyManager;
    }

    public (CurrencyStatistics Run, CurrencyStatistics Lifetime) Execute()
    {
        return (_currencyManager.RunStatistics, _currencyManager.LifetimeStatistics);
    }
}
