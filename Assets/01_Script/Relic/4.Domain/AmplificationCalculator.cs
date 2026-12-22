using System;
using System.Collections.Generic;
using System.Linq;

public static class AmplificationCalculator
{
    public static decimal Calculate(UserRelicDto item, IEnumerable<UserRelicDto> slots,
        IEnumerable<RelicEffectDto> effects, decimal limit)
    {
        var sources = effects.Where(e => e.EffectType == "adjacent_amplification");
        if (sources.Any(e => e.RelicId == item.RelicId))
        {
            return 1m;
        }

        var adjacent = slots.Where(x => Math.Abs(x.SlotIndex - item.SlotIndex) == 1);
        decimal bonus = adjacent.Join(sources, x => x.RelicId, e => e.RelicId, (_, e) => e.Value).Sum();
        return Math.Min(limit, 1m + bonus);
    }
}
