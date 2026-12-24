using System;
using System.Collections.Generic;
using System.Linq;

public static class SynergyDisplay
{
    public static string Details(SynergyStatus status, SynergyDto rule, ISet<string> owned,
        Func<string, string> relicName, string hint)
    {
        if (status.Discovery == SynergyDiscoveryState.Undiscovered)
        {
            return $"필요 유물 {rule.RequiredRelicIds.Length}개\n{hint}";
        }

        string state = status.IsActive ? "활성화" : "비활성화";
        string progress = $"{state}   {status.OwnedCount} / {rule.RequiredRelicIds.Length}";
        if (status.Discovery == SynergyDiscoveryState.Revealed)
        {
            // 재사용된 상태에 이전 효과가 남더라도 등록 전에는 힌트까지만 공개한다.
            return $"{progress}\n{status.Hint ?? hint}".TrimEnd();
        }

        string effect = string.IsNullOrWhiteSpace(status.EffectText) ? rule.EffectText : status.EffectText;
        // 관리 목록에서만 줄인다. 밸런스가 달라진 경우에는 전달받은 설명을 그대로 쓴다.
        if (effect == "파괴 장비 강화 단계 50% 계승, 최초 강화 확정 대성공, 파괴 확률 +5%p")
        {
            effect = "파괴 장비 강화 단계 50% 계승, 첫 강화 대성공 확정, 파괴율 +5%p";
        }
        return $"{progress}\n{Components(rule, owned, relicName)}\n{effect}";
    }

    // 유물마다 (미보유)를 붙이면 상세 칸을 넘으므로 보유와 미보유로 묶어 한 번씩만 표시한다.
    private static string Components(SynergyDto rule, ISet<string> owned, Func<string, string> relicName)
    {
        string held = string.Join(" · ", rule.RequiredRelicIds.Where(owned.Contains).Select(relicName));
        string missing = string.Join(" · ", rule.RequiredRelicIds.Where(id => !owned.Contains(id)).Select(relicName));
        if (missing.Length == 0)
        {
            return held;
        }
        return held.Length == 0 ? $"미보유: {missing}" : $"보유: {held} / 미보유: {missing}";
    }

    // 한 유물이 여러 시너지에 속하면 활성, 많이 모은 것, 기획 순서대로 하나를 고른다.
    // 등록 전에는 이 유물이 구성에 든다는 사실도 알리지 않는다.
    public static SynergyStatus Focus(IEnumerable<SynergyStatus> snapshot, Func<string, SynergyDto> rule, string relicId)
    {
        return snapshot
            .Where(status => status.Discovery == SynergyDiscoveryState.Completed)
            .Where(status => rule(status.SynergyId).RequiredRelicIds.Contains(relicId))
            .OrderByDescending(status => status.IsActive)
            .ThenByDescending(status => status.OwnedCount)
            .ThenBy(status => rule(status.SynergyId).SortOrder)
            .FirstOrDefault();
    }

    // 구성 유물이 한 칸에만 있으면 이을 것이 없다.
    public static int[] BondSlots(SynergyDto rule, UserRelicDto[] slots)
    {
        if (rule == null)
        {
            return Array.Empty<int>();
        }
        var bonded = slots.Where(slot => rule.RequiredRelicIds.Contains(slot.RelicId)).Select(slot => slot.SlotIndex).ToArray();
        return bonded.Length > 1 ? bonded : Array.Empty<int>();
    }

    public static string CompletionHeading(SynergyChangeDto change)
    {
        if (change.IsDual)
        {
            return "이중 시너지!";
        }
        return change.Activated.Any(item => item.Tier == "reactivated_this_run") ? "시너지 재활성화!" : "시너지 완성!";
    }

    public static string CompletionText(SynergyDto rule, SynergyChangeDto change)
    {
        // 이중 완성에 함께 등장한 기존 조합에는 이번 구매의 완성 등급을 붙이지 않는다.
        var activation = change.Activated.FirstOrDefault(item => item.SynergyId == rule.SynergyId);
        string state = activation?.Tier switch
        {
            "first_completion" => "최초 완성",
            "reactivated_this_run" => "재활성화",
            null => "활성 유지",
            _ => "활성화"
        };
        return $"{rule.Name} <size=75%>{state}</size>\n<size=72%>{rule.EffectText}</size>";
    }

    public static decimal Duration(SynergyChangeDto change, SynergyConfigDto config)
    {
        return change.Activated.Select(item => item.Tier switch
        {
            "first_completion" => config.FirstCompletionDuration,
            "completed_before" => config.CompletedBeforeDuration,
            "reactivated_this_run" => config.ReactivationDuration,
            _ => 0m
        }).DefaultIfEmpty().Max();
    }

    public static string[] AccentIds(SynergyChangeDto change)
    {
        return change.Activated.Select(item => item.SynergyId).Distinct().ToArray();
    }

    public static string[] CelebrationIds(SynergyChangeDto change, SynergyStatus[] snapshot)
    {
        if (change.Activated.Length == 0)
        {
            return Array.Empty<string>();
        }

        // 두 번째 시너지만 새로 활성화되어도 기존 아이콘까지 함께 표시한다.
        return change.IsDual
            ? snapshot.Where(s => s.IsActive).Select(s => s.SynergyId).Distinct().ToArray()
            : AccentIds(change);
    }
}
