// 화면에 보여 줄 재화 알림 한 건
public class CurrencyNotice
{
    public CurrencyNotice(CurrencyNoticeType type, long lostAmount = 0)
    {
        Type = type;
        LostAmount = lostAmount;
    }

    public CurrencyNoticeType Type { get; }

    // 상한 때문에 사라진 양. 부족 알림에서는 0이다.
    public long LostAmount { get; }

    public CurrencyType Currency =>
        Type is CurrencyNoticeType.GoldInsufficient or CurrencyNoticeType.GoldOverflow ? CurrencyType.Gold : CurrencyType.Ether;

    public bool IsShortage => Type is CurrencyNoticeType.GoldInsufficient or CurrencyNoticeType.EtherInsufficient;
}
