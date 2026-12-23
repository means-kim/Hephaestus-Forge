using System;

// 실제로 받은 재화의 규모별 입자 상한. 화면 연출에만 쓰고 정산에는 쓰지 않는다. 기본값은 인스펙터에서 조정한다.
[Serializable]
public class SaleParticleTiers
{
    public long[] GoldFrom = { 1, 100, 1000, 10000, 100000 };
    public int[] CoinLimits = { 3, 5, 8, 12, 16 };
    public long[] EtherFrom = { 1, 2, 3, 4, 6 };
    public int[] GemLimits = { 1, 2, 3, 4, 6 };

    public int Coins(long gold) => Limit(gold, GoldFrom, CoinLimits);

    public int Gems(long ether) => Limit(ether, EtherFrom, GemLimits);

    // 받은 것이 없으면 0이다. 양수인데 첫 구간보다 작으면 가장 작은 상한을 쓴다.
    private static int Limit(long amount, long[] from, int[] limits)
    {
        int count = Math.Min(from.Length, limits.Length);
        if (amount <= 0 || count == 0)
        {
            return 0;
        }
        int tier = 0;
        while (tier + 1 < count && amount >= from[tier + 1])
        {
            tier++;
        }
        return limits[tier];
    }
}
