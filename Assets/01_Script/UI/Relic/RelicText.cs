using System;
using System.Collections.Generic;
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

        if (item?.MaxCharges != null)
        {
            return $"{item.CurrentCharges}/{item.MaxCharges}";
        }
        return item?.RelicId == "R12" ? $"무료 {item.FreeStock}" : "";
    }

    private static string Usage(UserRelicDto item)
    {
        if (item.MaxUses.HasValue)
        {
            string reason = RelicStatSummary.RemainingUses(item) == 0 ? " (횟수 소진)" : "";
            return $"남은 횟수 {Counter(item)}{reason}";
        }
        if (item.MaxCharges.HasValue)
        {
            string reason = item.CurrentCharges == 0 ? " (충전 필요)" : "";
            return $"충전 {Counter(item)}{reason}";
        }
        return Counter(item);
    }

    public static string Current(UserRelicDto item)
    {
        decimal scale = item.Multiplier ?? 1m;
        string text = scale > 1m ? $"공명의 수정 적용 중 ×{scale:0.##}" : $"효과 ×{scale:0.##}";
        string usage = Usage(item);
        if (usage.Length > 0)
        {
            text += $"   {usage}";
        }
        if (item.Interval > 0)
        {
            text += item.RelicId switch
            {
                "R07" => $"   누적 실패 {item.GrowthCount}회",
                "R14" => $"   누적 파괴 {item.GrowthCount}회",
                _ => $"   주기 진행 {item.TriggerProgress}/{item.Interval}"
            };
        }
        return text;
    }

    public static string Stats(RelicStatSummary stats)
    {
        // 감소와 증가가 동시에 적용되면 순배율만으로 각 유물의 기여도를 알 수 없다.
        var modifiers = new List<string>();
        void Add(string label, decimal value, string unit)
        {
            if (value > 0)
            {
                modifiers.Add($"{label} {value.ToString(unit)}");
            }
        }

        Add("비용 감소", stats.Get("cost_reduction"), "0.##%");
        Add("비용 증가", stats.Get("cost_increase"), "0.##%");
        Add("파괴 가산", stats.Get("break_rate_add"), "0.###%p");
        Add("추가 에테르", stats.Get("extra_ether"), "0개");
        string extra = modifiers.Count > 0 ? "\n" + string.Join("   ", modifiers) : "";
        return $"성공 +{stats.SuccessAdd:0.###%}p    대성공 +{stats.GreatSuccessAdd:0.###%}p    파괴 감소 {stats.BreakReduction:0.##%}\n" +
            $"비용 ×{stats.CostMultiplier:0.########}    추가 강화 +{stats.AdditionalLevel}    판매 ×{stats.SaleMultiplier:0.######}    보호 {stats.ProtectionUses}회" + extra;
    }

    public static string Preview(RelicMovePreview preview, Func<string, string> name = null)
    {
        string text = "이동 후 예상 효과\n" + Stats(preview.After);
        foreach (var item in preview.After.Slots)
        {
            var old = preview.Before.Slots.First(x => x.RelicId == item.RelicId);
            decimal from = old.Multiplier ?? 1m;
            decimal to = item.Multiplier ?? 1m;
            if (from != to)
            {
                string color = to > from ? "#94E4B0" : "#FF997D";
                string label = name == null ? item.RelicId : name(item.RelicId);
                text += $"\n<color={color}>{label}  ×{from:0.##} → ×{to:0.##}</color>";
                if (Counter(old) != Counter(item))
                {
                    text += $"   {Usage(old)} → {Counter(item)}";
                }
                if (old.Interval != item.Interval)
                {
                    text += $"   주기 {old.Interval} → {item.Interval}회";
                }
            }
        }

        return text;
    }
}
