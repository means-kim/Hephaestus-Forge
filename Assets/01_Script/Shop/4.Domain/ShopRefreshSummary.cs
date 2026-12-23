using System.Collections.Generic;
using System.Linq;

public static class ShopRefreshSummary
{
    public static void CountFresh(ShopResponseDto result, ShopSlotDto[] slots, IEnumerable<RelicDto> catalog)
    {
        var legendary = catalog.Where(r => r.Grade == "legendary").Select(r => r.RelicId).ToHashSet();
        var fresh = slots.Where(s => s.IsNewSlot && !s.IsLocked).Where(s => !s.IsPurchased).ToArray();
        result.RefreshOrder = fresh.OrderBy(s => legendary.Contains(s.RelicId))
            .ThenBy(s => s.SlotIndex).Select(s => s.SlotIndex).ToArray();
        result.NewLegendaryCount = fresh.Count(s => legendary.Contains(s.RelicId));
        result.IsTripleLegendary = result.NewLegendaryCount == 3;
    }

    public static string Trigger(ShopResponseDto result)
    {
        return result.NewLegendaryCount switch
        {
            0 => "Refresh",
            3 => "TripleLegendary",
            _ => "Legendary"
        };
    }

    public static float Duration(ShopConfigDto config, ShopResponseDto result)
    {
        if (result.NewLegendaryCount == 3)
        {
            return config.TripleLegendaryDuration;
        }

        return result.NewLegendaryCount > 0 ? config.LegendaryRefreshDuration : config.RefreshDuration;
    }
}
