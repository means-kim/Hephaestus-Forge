using System;
using System.Collections.Generic;
using System.Linq;

public static class BuffDisplayText
{
    public const int Capacity = 8;

    public static BuffStateDto RefreshHover(IReadOnlyList<BuffStateDto> previous,
        IReadOnlyList<BuffStateDto> current, BuffStateDto hovered)
    {
        if (previous == null || hovered == null)
        {
            return null;
        }
        int visible = Math.Min(Capacity, Math.Min(previous.Count, current.Count));
        for (int i = 0; i < visible; i++)
        {
            if (previous[i] == hovered)
            {
                return current[i];
            }
        }
        return null;
    }

    public static int Seconds(double ms) => (int)Math.Ceiling(Math.Max(0, ms) / 1000d);

    public static float Fill(double ms, int duration)
    {
        return duration <= 0 ? 0f : (float)Math.Clamp(ms / duration, 0d, 1d);
    }

    public static bool Blink(double ms, bool paused) => !paused && ms is > 0 and <= 5000;

    public static string Counter(BuffStateDto item, double ms)
    {
        if (item.DurationMs.HasValue)
        {
            return $"{Seconds(ms)}초";
        }

        if (item.TargetLevel.HasValue)
        {
            return $"+{item.TargetLevel}";
        }

        return item.RemainingUses.HasValue ? $"{item.RemainingUses}회" : "";
    }

    public static string Tooltip(BuffStateDto item, string name, string effect, double ms, bool paused)
    {
        var lines = new List<string> { item.Level.HasValue ? $"{name} Lv.{item.Level}" : name };
        if (!string.IsNullOrWhiteSpace(effect))
        {
            lines.Add(effect);
        }

        string count = Counter(item, ms);
        if (count.Length > 0)
        {
            lines.Add(item.TargetLevel.HasValue ? $"{count} 달성 시 종료" : $"남은 효과 {count}");
        }

        if (item.EquipmentInstanceId.HasValue)
        {
            lines.Add(item.SourceId == "SB04" ? "귀속 장비 판매·파괴 시 해제" : "장비 판매·보관·교체 시 해제");
        }

        if (!item.IsApplicable)
        {
            lines.Add(item.Reason switch
            {
                "FINAL_ENHANCE" => "최종 강화에 적용 불가",
                "REPLACED" => "다른 효과가 우선 적용됨",
                "STORED" => "귀속 장비 보관 중",
                _ => "현재 적용 불가"
            });
        }

        if (item.DurationMs.HasValue && paused)
        {
            lines.Add("시간 정지 중");
        }
        else if (item.DurationMs.HasValue && !item.IsApplicable)
        {
            // 적용 불가 아이콘이 일시정지 모양이라 시간이 멈춘 것으로 오해하지 않게 알린다.
            lines.Add("남은 시간은 계속 감소");
        }

        return string.Join("\n", lines);
    }

    // 판매·보관 담당 화면에서 실제로 해제되는 목록만 전달한다.
    public static string Warning(IEnumerable<string> lostNames)
    {
        string names = string.Join(", ", lostNames.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct());
        return names.Length == 0 ? "" : $"사라지는 효과  {names}";
    }
}
