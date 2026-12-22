// 획득·소비 4항목. 회차 통계와 누적 통계에 함께 쓴다.
public class CurrencyStatistics
{
    public CurrencyStatistics(CurrencyLifetimeStatsDto dto)
    {
        GoldEarned = dto.GoldEarned;
        GoldSpent = dto.GoldSpent;
        EtherEarned = dto.EtherEarned;
        EtherSpent = dto.EtherSpent;
    }

    public long GoldEarned { get; }

    public long GoldSpent { get; }

    public long EtherEarned { get; }

    public long EtherSpent { get; }
}
