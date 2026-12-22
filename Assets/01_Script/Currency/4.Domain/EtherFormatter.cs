using System.Globalization;

// 에테르는 줄이지 않고 정수로 표시한다. 누적 통계는 999를 넘을 수 있어 천 단위로 구분한다.
public static class EtherFormatter
{
    public static string Format(long ether)
    {
        return ether.ToString("N0", CultureInfo.InvariantCulture);
    }
}
