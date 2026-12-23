using System;
using System.Globalization;

// 분석 기록에 넣는 시각의 형식. UTC만 받는다.
public static class AnalyticsTime
{
    public static string ToText(DateTime utc)
    {
        return utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
    }
}
