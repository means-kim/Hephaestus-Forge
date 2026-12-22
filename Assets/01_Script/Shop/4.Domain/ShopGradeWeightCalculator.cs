using System;
using System.Collections.Generic;
using System.Linq;

public static class ShopGradeWeightCalculator
{
    public static ShopProbabilityDto Calculate(IEnumerable<ShopProbabilityDto> table, int highest,
        IEnumerable<string> grades, decimal rareBonus = 0, decimal legendaryBonus = 0)
    {
        int level = Math.Min(highest, 99);
        var row = table.Single(x => x.MinLevel <= level && level <= x.MaxLevel);
        var available = new HashSet<string>(grades);
        decimal common = available.Contains("common") ? row.CommonWeight - 100 * (rareBonus + legendaryBonus) : 0;
        decimal rare = available.Contains("rare") ? row.RareWeight + 100 * rareBonus : 0;
        decimal legendary = available.Contains("legendary") ? row.LegendaryWeight + 100 * legendaryBonus : 0;
        decimal total = common + rare + legendary;
        if (total <= 0)
        {
            throw new InvalidOperationException("상점 후보가 없습니다.");
        }

        return new ShopProbabilityDto
        {
            MinLevel = row.MinLevel,
            MaxLevel = row.MaxLevel,
            CommonWeight = 100 * common / total,
            RareWeight = 100 * rare / total,
            LegendaryWeight = 100 * legendary / total
        };
    }
}
