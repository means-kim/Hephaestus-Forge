using System;
using System.Collections.Generic;
using System.Linq;

public class RelicStatSummary
{
    public UserRelicDto[] Slots { get; }
    public Dictionary<string, decimal> Values { get; } = new Dictionary<string, decimal>();
    public decimal SuccessAdd => Get("success_rate") + Get("growth_on_fail");
    public decimal GreatSuccessAdd => Get("great_success_rate") + Get("growth_on_break") + Get("combo_great_success");
    public decimal BreakReduction => Get("break_reduction");
    public decimal CostMultiplier => Math.Max(0.2m, 1 - Get("cost_reduction")) * (1 + Get("cost_increase"));
    public decimal AdditionalLevel => Get("additional_level") + Get("combo_additional_level");
    public decimal SaleMultiplier { get; private set; } = 1m;
    public int ProtectionUses => Slots.Where(x => x.RelicId == "R11").Sum(RemainingUses)
        + Slots.Where(x => x.RelicId == "R18").Sum(x => x.CurrentCharges);

    public RelicStatSummary(UserRelicDto[] slots)
    {
        Slots = slots;
    }

    public static int RemainingUses(UserRelicDto item)
    {
        return Math.Max(0, item.MaxUses.GetValueOrDefault() - item.ConsumedUses);
    }

    public decimal Get(string key)
    {
        return Values.TryGetValue(key, out decimal value) ? value : 0;
    }

    public void Add(string key, decimal value)
    {
        Values[key] = Get(key) + value;
        if (key == "sale_bonus")
        {
            SaleMultiplier = Math.Min(3m, SaleMultiplier * (1 + value));
        }
    }
}
