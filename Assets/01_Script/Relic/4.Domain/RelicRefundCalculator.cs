using System;

public static class RelicRefundCalculator
{
    public static int Calculate(UserRelicDto item, decimal rate, int? baseUses)
    {
        decimal refund = item.PurchasePrice * rate;
        if (baseUses.HasValue)
        {
            refund = refund * Math.Max(0, baseUses.Value - item.ConsumedUses) / baseUses.Value;
        }

        return (int)Math.Floor(refund);
    }
}
