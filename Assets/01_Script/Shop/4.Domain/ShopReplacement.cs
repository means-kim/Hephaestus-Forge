using System;

public class ShopReplacement
{
    public ShopReplacement(RelicMovePreview move, int ether, int price, int limit)
    {
        Move = move;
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
}
