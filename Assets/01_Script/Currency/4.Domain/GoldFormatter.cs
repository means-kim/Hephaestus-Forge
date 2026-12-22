using System.Globalization;

// 골드를 만·억 단위로 줄여 표시한다. 실제보다 많아 보이지 않게 소수 둘째 자리 아래는 버린다.
public static class GoldFormatter
{
    private const long Man = 10_000;
    private const long Eok = 100_000_000;

    public static string Format(long gold)
    {
        if (gold >= Eok)
        {
            return FormatUnit(gold, Eok, "억");
        }

        return gold >= Man ? FormatUnit(gold, Man, "만") : $"{Group(gold)} G";
    }

    // 소수 계산의 반올림을 피하려고 정수로만 나눈다.
    private static string FormatUnit(long gold, long unit, string unitName)
    {
        long hundredths = gold % unit / (unit / 100);
        return $"{Group(gold / unit)}.{hundredths:00}{unitName} G";
    }

    private static string Group(long value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
