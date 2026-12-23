using System.Linq;

public static class RelicText
{
    public static string IconFallback(UserRelicDto item, bool hasIcon)
    {
        return item == null ? "—" : hasIcon ? "" : item.RelicId;
    }

    public static string Counter(UserRelicDto item)
    {
        if (item?.MaxUses != null)
        {
            return $"{RelicStatSummary.RemainingUses(item)}/{item.MaxUses}";
        }

        return item?.MaxCharges != null ? $"{item.CurrentCharges}/{item.MaxCharges}" : "";
    }

    public static string Stats(RelicStatSummary stats)
    {
        return $"성공 +{stats.SuccessAdd:0.##%}    대성공 +{stats.GreatSuccessAdd:0.##%}    파괴 감소 {stats.BreakReduction:0.##%}\n" +
            $"비용 ×{stats.CostMultiplier:0.##}    추가 강화 +{stats.AdditionalLevel}    판매 ×{stats.SaleMultiplier:0.##}    보호 {stats.ProtectionUses}회";
    }

    public static string Preview(RelicMovePreview preview)
    {
        string text = "이동 후 예상 효과\n" + Stats(preview.After);
        foreach (var item in preview.After.Slots)
        {
            var old = preview.Before.Slots.First(x => x.RelicId == item.RelicId);
            if (old.Multiplier != item.Multiplier)
            {
                string color = item.Multiplier > old.Multiplier ? "#94E4B0" : "#FF997D";
                text += $"\n<color={color}>{item.RelicId}  ×{old.Multiplier:0.##} → ×{item.Multiplier:0.##}</color>";
            }
        }

        return text;
    }
}
