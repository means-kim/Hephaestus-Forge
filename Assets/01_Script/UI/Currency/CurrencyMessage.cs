// 재화 알림 문구. 한글 폰트가 없어 영어로 표시한다.
public static class CurrencyMessage
{
    public static string Get(CurrencyNotice notice)
    {
        return notice.Type switch
        {
            CurrencyNoticeType.GoldInsufficient => "Not enough gold.",
            CurrencyNoticeType.EtherInsufficient => "Not enough ether.",
            CurrencyNoticeType.GoldOverflow => GetOverflow("Gold", GoldFormatter.Format(notice.LostAmount), notice.LostAmount),
            _ => GetOverflow("Ether", $"{EtherFormatter.Format(notice.LostAmount)} ether", notice.LostAmount)
        };
    }

    // 사라진 양이 없으면 상한에 닿았다는 것만 알린다.
    private static string GetOverflow(string name, string lostText, long lostAmount)
    {
        return lostAmount > 0 ? $"{name} is full. {lostText} was lost." : $"{name} is full.";
    }
}
