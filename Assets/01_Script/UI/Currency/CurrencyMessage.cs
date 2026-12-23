using System.Globalization;

// 보유 골드와 달리 소멸량은 축약으로 자릿수를 잃지 않도록 전체 정수로 표시한다.
public static class CurrencyMessage
{
    public static string Get(CurrencyNotice notice)
    {
        string lost = notice.LostAmount.ToString("N0", CultureInfo.InvariantCulture);
        return notice.Type switch
        {
            CurrencyNoticeType.GoldInsufficient => "골드가 부족합니다.",
            CurrencyNoticeType.EtherInsufficient => "에테르가 부족합니다.",
            CurrencyNoticeType.GoldOverflow when notice.LostAmount > 0 => $"초과된 {lost} G가 소멸했습니다.",
            CurrencyNoticeType.EtherOverflow when notice.LostAmount > 0 => $"초과된 에테르 {lost}개가 소멸했습니다.",
            CurrencyNoticeType.GoldOverflow => "골드 최대 보유량에 도달했습니다.",
            CurrencyNoticeType.EtherOverflow => "에테르 최대 보유량에 도달했습니다.",
            _ => ""
        };
    }
}
