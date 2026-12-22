// 서버가 확정한 보유량. 만든 뒤에는 바뀌지 않는다.
public class CurrencyBalance
{
    public CurrencyBalance(CurrencySnapshotDto dto)
    {
        Gold = dto.Gold;
        Ether = dto.Ether;
        InitialGold = dto.RunInitialGold;
        InitialEther = dto.RunInitialEther;
    }

    public long Gold { get; }

    public int Ether { get; }

    public long InitialGold { get; }

    public int InitialEther { get; }

    // 화면의 축약 금액이 아니라 원본 정수로 판단한다.
    public bool CanSpend(CurrencyType type, long amount)
    {
        return (type == CurrencyType.Gold ? Gold : Ether) >= amount;
    }
}
