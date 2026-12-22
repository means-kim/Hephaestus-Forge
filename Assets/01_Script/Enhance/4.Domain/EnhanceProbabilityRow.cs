using System;

// 상세 확률 화면의 한 줄. 값은 백분율이고 소수 첫째 자리까지 반올림한다.
public class EnhanceProbabilityRow
{
    public EnhanceProbabilityRow(string stage, EnhanceRatesDto rates)
    {
        Stage = stage;
        GreatSuccess = ToPercent(rates.GreatSuccess);
        Success = ToPercent(rates.Success);
        Failure = ToPercent(rates.Failure);
        Slip = ToPercent(rates.Slip);
        GreatFailure = ToPercent(rates.GreatFailure);
        Destroy = ToPercent(rates.Destroy);
    }

    // base, relic, synergy, buff, final
    public string Stage { get; }

    public decimal GreatSuccess { get; }

    public decimal Success { get; }

    public decimal Failure { get; }

    public decimal Slip { get; }

    public decimal GreatFailure { get; }

    public decimal Destroy { get; }

    private static decimal ToPercent(decimal rate)
    {
        return Math.Round(rate * 100, 1, MidpointRounding.AwayFromZero);
    }
}
