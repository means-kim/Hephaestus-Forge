// 화면에 표시할 재화 상태. 골드는 숫자를 세는 연출이 있어 원본 값도 넘긴다.
public class CurrencyDisplay
{
    public CurrencyDisplay(CurrencyBalance balance, GoldState goldState)
    {
        Gold = balance.Gold;
        EtherText = EtherFormatter.Format(balance.Ether);
        GoldState = goldState;
    }

    public long Gold { get; }

    public string EtherText { get; }

    public GoldState GoldState { get; }
}
