using System;

// 재화가 한 번 바뀐 결과. 알림과 연출에 쓴다.
public class CurrencyChange
{
    public CurrencyChange(CurrencyChangeDto dto)
    {
        Type = Parse<CurrencyType>(dto.Currency);
        Reason = Parse<CurrencyReason>(dto.Reason);
        Requested = dto.Requested;
        Actual = dto.Actual;
        Overflow = dto.Overflow;
        Previous = dto.Previous;
        Current = dto.Current;
    }

    public CurrencyType Type { get; }

    public CurrencyReason Reason { get; }

    public long Requested { get; }

    public long Actual { get; }

    // 상한 때문에 사라진 양
    public long Overflow { get; }

    public long Previous { get; }

    public long Current { get; }

    // 서버의 snake_case 이름을 열거형으로 바꾼다.
    private static T Parse<T>(string value) where T : struct
    {
        return Enum.Parse<T>(value.Replace("_", string.Empty), true);
    }
}
