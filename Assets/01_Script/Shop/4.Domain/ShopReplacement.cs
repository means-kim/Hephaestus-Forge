using System;
using System.Linq;

public class ShopReplacement
{
    private readonly int _ether;

    public ShopReplacement(RelicMovePreview move, int ether, int price, int limit)
    {
        Move = move;
        _ether = ether;
        int net = ether + move.Refund - price;
        Missing = Math.Max(0, -net);
        Balance = Math.Clamp(net, 0, limit);
        Overflow = Math.Max(0, net - limit);
    }

    public RelicMovePreview Move { get; }
    public SynergyPreview Synergy { get; set; }
    public int Missing { get; }
    public int Balance { get; }
    public int Overflow { get; }

    // 같은 배치라도 사용 횟수와 성장, 증폭이 바뀌면 반환액이나 교체 효과가 달라진다.
    public bool Matches(UserRelicDto[] current, int ether)
    {
        return ether == _ether && current.Select(PreviewState).SequenceEqual(Move.Before.Slots.Select(PreviewState));
    }

    private static (int, string, string, int, int, int, decimal?) PreviewState(UserRelicDto item)
    {
        return (item.SlotIndex, item.InstanceId, item.RelicId, item.PurchasePrice,
            item.ConsumedUses, item.GrowthCount, item.Multiplier);
    }
}
